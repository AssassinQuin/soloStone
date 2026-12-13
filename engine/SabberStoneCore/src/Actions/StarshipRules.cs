using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 星舰（Starship）：本方星舰配件随从死去时记在账上，随时花 5 费把「发射星舰」这个动作按下去，
    /// 召唤一艘带着全部已死配件的属性值总和与效果的星舰随从。
    /// <para>规则（Hearthstone Wiki 的 Starship 页，2026-12-12 查）：</para>
    /// 「When a player's first Starship Piece dies in a game, a Permanent Starship is summoned for them. The Starship
    /// gains the effects and stats of each of the owner's Starship Pieces that have died this game, and can be summoned
    /// to the board by paying 5 mana」；「Starships are Permanent, functioning similarly to Dormant minions」；
    /// 「At any point in the player's following turns, they can choose to "launch" the Starship by clicking on it and
    /// confirming the launch, as well as paying 5 mana to do so. Once launched, the Permanent Starship will be replaced
    /// with a minion that has the combined stats and effects of all friendly Starship Pieces that died that game (or
    /// after the launch of the previous Starship)」；「After a Starship is launched, the next Starship Piece minion that
    /// dies that game will summon a new Permanent Starship, restarting its progress (none of the stats or effects of
    /// the previous Starship will carry over to it)」；「Some cards have a condition that says "If you're building a
    /// Starship...". This condition is active as long as the player has a Starship on board waiting for launch, but
    /// hasn't been launched yet」；「Paladin, Shaman, and Warrior launch Battlecruiser as their Starship, which is a Mech
    /// unlike the ships launched by other classes」、Mage 和 Priest「use the neutral Starship, The Exile's Hope」（其余六个
    /// 职业各有一艘只是外观不同的船）。
    /// <para>引擎里各条落在哪：</para>
    /// 账记在控制者自己的标签上（<see cref="PieceCount"/> 等，游戏克隆随底座一起带走；不放英雄身上，英雄会被换掉）。
    /// 近似：等待发射的 Permanent 不建实体、不占战场格——账就是那艘船，发射直接把合成后的随从召唤进场（Wiki 说它
    /// 「is summoned」在配件死时、「functioning similarly to Dormant minions」，外观的事记在追踪表第 9 节）。配件是不是
    /// 配件看定义行的 3568 标签（STARSHIP_PIECE 机制，引擎的 GameTag 枚举里没有名字）：<see cref="IsPiece"/>。
    /// 死亡在两个结算点各挂一次（<see cref="AfterMinionDeaths"/>，Game.GraveYard 和 Game.ResolveMixedBoardDeaths，
    /// 同注能 HandProgressRules.AfterMinionDeaths 的两个调用处）：攻血按死时的当前值（进墓地会把附魔清掉，所以两个
    /// 调用处在清场前先记下数值）。发射是一个玩家任务（<see cref="Tasks.PlayerTasks.LaunchStarshipTask"/>，
    /// LAUNCH_STARSHIP），在 <see cref="Model.Entities.Controller.Options"/> 里列出（<see cref="CanLaunch"/>：轮到本方、
    /// 无挂起选择、至少一张配件、法力够、战场没满），照打出的牌付费用（<see cref="Generic.SpendMana"/>）。发射不是攻击、
    /// 不花攻击次数。船是 0/0 的定义行（SC_999t / GDB_100t2），总和写进它自己的攻血（Breakdance 舞者的写法，写完再召唤），之后伤害
    /// 治疗都对着新的生命值；召唤当回合召唤失调，下一回合照普通随从攻击。每个记了账的配件的「Also triggers on launch」
    /// 效果（<see cref="Model.Card.StarshipLaunchTask"/>）照死亡顺序、以船为来源结算。发射后清账：下一张死掉的配件开一艘
    /// 新船，「After a Starship is launched…restarting its progress」；「Transforms if you launched a Starship this game」
    /// 的卡（<see cref="Model.Card.TransformAfterLaunch"/>）在发射那一刻变换场上和手里的，之后从手里打出的进战场就是变换后
    /// 的那张（<see cref="TransformOnPlay"/>，打牌路径上一次调用）；牌库里的副本不碰。「If you're building a Starship」
    /// 是 <see cref="Building"/>。船不进任何随机和发现池（<see cref="DeckbuildingRules.NeverGenerated"/>，它们本来就不可收集）。
    /// 没建模的：TITANS 时期带亡语的旧配件（联赛里没有这样的配件，见追踪表第 9 节）；星舰的金色/异画品质（纯外观）；
    /// 近似：十二个槽记不下超过十二张配件的卡牌 ID——数值照加，发射效果只认前十二张（简报定的槽数）。
    /// </summary>
    internal static class StarshipRules
    {
        // 引擎内部标签，记在控制者身上。32700 到 32704（OldGodRules、TitanRules、SargerasTheDestroyer.FelFueledTag）
        // 和 32710 到 32712（SwapRules）已被占用，这里从 32720 起。
        internal const GameTag PieceCount = (GameTag)32720;
        internal const GameTag AttackSum = (GameTag)32721;
        internal const GameTag HealthSum = (GameTag)32722;
        internal const GameTag Launched = (GameTag)32723;
        internal const GameTag PieceBase = (GameTag)32724;   // 十二个槽：PieceBase 到 PieceBase + 11，死亡顺序

        internal const string Battlecruiser = "SC_999t";
        internal const string ExilesHope = "GDB_100t2";
        private const int PieceSlots = 12;

        /// <summary>一张星舰配件：定义行带 3568（STARSHIP_PIECE 机制；引擎的枚举里没有名字，照数字读）。</summary>
        internal static bool IsPiece(Card card) => card != null && card[(GameTag)3568] == 1;

        /// <summary>两艘船（不进任何池；它们本来就不可收集，这里再挡一道）。</summary>
        internal static bool IsShip(string id) => id == Battlecruiser || id == ExilesHope;

        /// <summary>已记的配件张数（也就是这艘船到目前为止收了几张）。</summary>
        internal static int Pieces(Controller owner) => owner[PieceCount];

        /// <summary>已死配件的攻击力总和；发射时写进船自己的攻击。</summary>
        internal static int Attack(Controller owner) => owner[AttackSum];

        /// <summary>已死配件的生命值总和；发射时写进船自己的生命。</summary>
        internal static int Health(Controller owner) => owner[HealthSum];

        /// <summary>「If you're building a Starship」：账上至少一张配件（发射清账，所以正在攒第二艘时它又为真）。</summary>
        internal static bool Building(Controller owner) => owner[PieceCount] > 0;

        /// <summary>这局发射过星舰没有（「Transforms if you launched a Starship this game」，一局一直为真）。</summary>
        internal static bool LaunchedThisGame(Controller owner) => owner[Launched] != 0;

        /// <summary>发射的费用：Wiki「paying 5 mana」。联赛里没有改它的卡，留这个口子。</summary>
        internal static int LaunchCost(Controller owner) => 5;

        /// <summary>
        /// 一批随从死去之后调用（两个死亡结算点，同注能）：一张是配件就把它死时的攻血和 dbfId 记进它主人的账。
        /// statsAtDeath 是结算点在清场（进墓地会把附魔清掉）之前记下的死时数值；照主人记，不管死在哪边的场上。
        /// </summary>
        internal static void AfterMinionDeaths(Game game, System.Collections.Generic.IEnumerable<Minion> dead,
            System.Collections.Generic.IReadOnlyDictionary<int, (int Attack, int Health)> statsAtDeath)
        {
            if (dead == null) return;
            foreach (Minion minion in dead)
            {
                if (!IsPiece(minion.Card)) continue;
                statsAtDeath.TryGetValue(minion.Id, out var stats);
                var owner = minion.Controller;
                owner[PieceCount]++;
                owner[AttackSum] += stats.Attack;
                owner[HealthSum] += stats.Health;
                int slot = owner[PieceCount] - 1;
                if (slot < PieceSlots) owner[(GameTag)((int)PieceBase + slot)] = minion.Card.AssetId;
                // 近似：只有十二个槽（简报定的），多出来的配件数值照记、发射效果认不到它。
            }
        }

        /// <summary>现在能不能发射：轮到本方、对局照常、无挂起选择、没有悬着的效果，至少记了一张配件、法力够、战场没满。</summary>
        internal static bool CanLaunch(Controller owner)
        {
            return owner != null && owner.Game.CurrentPlayer == owner && owner.Game.State == State.RUNNING
                && owner.Game.Step == Step.MAIN_ACTION && owner.Game.Player1.Choice == null && owner.Game.Player2.Choice == null
                && !owner.Game.Resolution.HasSuspendedEffect
                && owner[PieceCount] > 0 && owner.RemainingMana >= LaunchCost(owner) && !owner.BoardZone.IsFull;
        }

        /// <summary>这一方发射哪艘船：圣骑士、萨满、战士是战列巡航舰（机械），其余全用流亡者的希望。</summary>
        internal static string ShipCard(Controller owner)
        {
            // 近似：Death Knight、Demon Hunter、Druid、Hunter、Rogue、Warlock 六个职业自己那艘只是外观不同（Wiki），
            // 没有建模，和 Mage、Priest 一样发中立的流亡者的希望——联赛里没有这几个职业的配件，纯外观不影响结算。
            var cls = owner.HeroClass;
            return cls == CardClass.PALADIN || cls == CardClass.SHAMAN || cls == CardClass.WARRIOR ? Battlecruiser : ExilesHope;
        }

        /// <summary>
        /// 发射：付 5 费（照打出的牌付费用那一条路），召唤船（定义行 0/0，总和写进它自己的攻血，Breakdance 舞者的写法，
        /// 伤害治疗从此对着新数值），再把每个记了账的配件的发射效果照死亡顺序、以船为来源结算，最后置「这局发射过」、
        /// 清账（下一张死掉的配件开一艘新船）、变换「发射后变身」的卡。
        /// </summary>
        internal static bool Launch(Controller owner)
        {
            if (!CanLaunch(owner)) return false;
            var game = owner.Game;
            int attack = Attack(owner), health = Health(owner), cost = LaunchCost(owner);
            var ship = (Minion)Entity.FromCard(owner, Cards.FromId(ShipCard(owner)));
            if (game.History)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, owner.Id, ship.Card.Id, -1, 0));
            game.Facts.AcceptPlayerAction(ship);
            owner.NumOptionsPlayedThisTurn++;
            // 费用照打出的牌付（CostRules.CommitPayment 付的也是 Generic.SpendMana 这一个；这里船做支付记录的来源）。
            Generic.SpendMana(owner, ship, cost);
            // 先写攻血再召唤：船进场时带着合体后的数值，进场触发和它们中间的死亡结算看到的都是它
            // （0/0 进场会在那些结算里被当成已死；2026-12-13 审查时改）。
            ship.AttackDamage = attack;
            ship.BaseHealth = health;
            Generic.SummonBlock(game, ship, -1, null);
            // 记了账的配件的「Also triggers on launch」，照死亡顺序、以船为来源（CanLaunch 查过战场没满，
            // SummonBlock 不会撞 ZoneException）。
            for (int i = 0; i < PieceSlots && i < owner[PieceCount]; i++)
            {
                int dbf = owner[(GameTag)((int)PieceBase + i)];
                if (dbf == 0) break;
                var task = Cards.FromAssetId(dbf)?.StarshipLaunchTask;
                if (task == null) continue;
                game.TaskQueue.StartEvent();
                try
                {
                    game.TaskQueue.Enqueue(task, owner, ship, null);
                    game.ProcessTasks();
                    game.DeathProcessingAndAuraUpdate();
                }
                finally { game.TaskQueue.EndEvent(); }
            }
            owner[Launched] = 1;
            owner[PieceCount] = 0;
            owner[AttackSum] = 0;
            owner[HealthSum] = 0;
            for (int i = 0; i < PieceSlots; i++) owner[(GameTag)((int)PieceBase + i)] = 0;
            TransformAfterALaunch(owner);
            game.DeathProcessingAndAuraUpdate();
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            return true;
        }

        /// <summary>「Transforms if you launched a Starship this game」：发射那一刻变换主人场上和手里的每张这样的卡
        /// （场上走引擎自己的换定义路、清附魔；手里照熔锻的写法、保留手里的附魔）。牌库里的副本不碰。</summary>
        private static void TransformAfterALaunch(Controller owner)
        {
            foreach (Minion minion in owner.BoardZone.Where(m => m.Card.TransformAfterLaunch != null).ToArray())
                Generic.ChangeEntityBlock(owner, minion, Cards.FromId(minion.Card.TransformAfterLaunch), true);
            foreach (IPlayable card in owner.HandZone.Where(c => c.Card.TransformAfterLaunch != null).ToArray())
                HandProgressRules.TransformKeepingEnchantments(card, Cards.FromId(card.Card.TransformAfterLaunch));
        }

        /// <summary>发射之后从手里打出的「发射后变身」卡：进战场就已经是变换后的那张（打牌路径上的一次调用，见 PlayCard）。
        /// 近似：这一步走换定义的那条路，不带手牌里的附魔（保留附魔的换法只写在手牌里）；发射之后才进手、
        /// 手里又带着附魔的恶火，联赛的牌表里不会出现。</summary>
        internal static void TransformOnPlay(Controller owner, Minion played)
        {
            if (played == null || played.Card.TransformAfterLaunch == null || !LaunchedThisGame(owner)
                || played.Zone != owner.BoardZone) return;
            Generic.ChangeEntityBlock(owner, played, Cards.FromId(played.Card.TransformAfterLaunch), true);
        }
    }
}
