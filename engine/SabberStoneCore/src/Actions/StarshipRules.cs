using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 星舰（Starship）：本方星舰配件随从死去时记在账上，并且有一艘「等待发射」的星舰实体上场——场上实体、
    /// 占一个战场格、按普通随从被打和移动；随时花 5 费把「发射星舰」这个动作按下去：等待的船离场（不是死亡），
    /// 一艘带着全部已死配件的属性值总和与效果的星舰随从按它的位子召唤进场。
    /// <para>规则出处是 Hearthstone Wiki 的 Starship 页：</para>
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
    /// <para>实机证据（重演库 game-2026_12_14_19_14_53-04 第 21/22 步，引它改掉了「等待发射不建实体」的旧近似）：
    /// 7/7 的超级电容器（战吼挂满六层 +1/+1）被多米诺效应的第 8 跳打死，SC_999t 在它原来的位子（1 号位）上场、
    /// 1/1——正是 SC_405 定义行的基线值；它之后几个回合都按普通随从被打、随局面挪位。三件事由此定死：
    /// ① 船是场上实体（占格、可被常规移除 effects 影响、能被攻击）；② 船带的是配件定义行的基线值，配件死时身上的
    /// 战吼/附魔加成不进船；③ 船的进场不触发召唤——同批的安保自动机 TSC_928（AFTER_SUMMON「在你召唤一个机械后
    /// +1/+1」）没有为它长大，所以「whenever you summon」一样不认它（<see cref="SummonWaitingShip"/> 不走
    /// SummonBlock 的触发，也不进 <see cref="Game.SummonedMinions"/>）。</para>
    /// <para>引擎里各条落在哪：</para>
    /// 账记在控制者自己的标签上（<see cref="PieceCount"/> 等，游戏克隆随底座一起带走；不放英雄身上，英雄会被换掉），
    /// 攻血记定义行的基线值（见上）。等待发射的船是船卡（SC_999t / GDB_100t2）的随从实体，身上带
    /// <see cref="PermanentMark"/> 标记（<see cref="WaitingShip"/> 按标记找，合体随从同卡不带标记）；首个配件死去时
    /// 按 <see cref="Game.SummonedMinions"/> 之外的安静路子上场（占死掉配件的位子，照重生 ResolveReborns 的写法），
    /// 后续配件的基线攻血直接累加到它身上，不新召。配件是不是配件看定义行的 3568 标签（STARSHIP_PIECE 机制，引擎的
    /// GameTag 枚举里没有名字）：<see cref="IsPiece"/>。死亡在两个结算点各挂一次（<see cref="AfterMinionDeaths"/>，
    /// Game.GraveYard 和 Game.ResolveMixedBoardDeaths，同注能 HandProgressRules.AfterMinionDeaths 的两个调用处）。
    /// 发射是一个玩家任务（<see cref="Tasks.PlayerTasks.LaunchStarshipTask"/>，LAUNCH_STARSHIP），在
    /// <see cref="Model.Entities.Controller.Options"/> 里列出（<see cref="CanLaunch"/>：轮到本方、无挂起选择、至少一张
    /// 配件、法力够，有等待的船在场（顶替它，不用空格）或者战场没满），照打出的牌付费用（<see cref="Generic.SpendMana"/>）。
    /// 发射不是攻击、不花攻击次数；等待的船走 <see cref="Generic.RemoveMinionFromGame"/> 离场（Reset 后进 setaside，
    /// 复活效果找不到它），合体随从按它的位子 <see cref="Generic.SummonBlock"/> 进场——召唤触发照常打在这艘合体船上
    /// （实机没有发射那一步的记录，发射照旧引擎的召唤路子）。船是 0/0 的定义行（SC_999t / GDB_100t2），账上的总和写进
    /// 它自己的攻血（Breakdance 舞者的写法，写完再召唤），之后伤害治疗都对着新的生命值；发射当回合召唤失调，下一回合照
    /// 普通随从攻击。每个记了账的配件的「Also triggers on launch」效果（<see cref="Model.Card.StarshipLaunchTask"/>）
    /// 照死亡顺序、以船为来源结算，这时等待的船已经离场——发射效果数「其他友方随从」看不到它。发射后清账：下一张死掉的
    /// 配件开一艘新船，「After a Starship is launched…restarting its progress」；「Transforms if you launched a Starship
    /// this game」的卡（<see cref="Model.Card.TransformAfterLaunch"/>）在发射那一刻变换场上和手里的，之后从手里打出的
    /// 进战场就是变换后的那张（<see cref="TransformOnPlay"/>，打牌路径上一次调用）；牌库里的副本不碰。
    /// 「If you're building a Starship」是 <see cref="Building"/>。船不进任何随机和发现池
    /// （<see cref="DeckbuildingRules.NeverGenerated"/>，它们本来就不可收集）。
    /// 等待的船被杀掉、变走、回手：账还在（船只是账的在场形态），下一张死掉的配件要么把它补召回来（记账时没有等待的船
    /// 就召一艘，带账上全部配件）、要么更新新召的那艘。没建模的：TITANS 时期带亡语的旧配件（联赛里没有这样的配件，见
    /// 追踪表第 9 节）；星舰的金色/异画品质（纯外观）；近似：十二个槽记不下超过十二张配件的卡牌 ID——数值照加，发射效果
    /// 只认前十二张（简报定的槽数）。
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
        // 记在等待发射的船实体上（合体随从同卡不带它；克隆随实体一起走）。
        internal const GameTag PermanentMark = (GameTag)32736;

        internal const string Battlecruiser = "SC_999t";
        internal const string ExilesHope = "GDB_100t2";
        private const int PieceSlots = 12;

        /// <summary>一张星舰配件：定义行带 3568（STARSHIP_PIECE 机制；引擎的枚举里没有名字，照数字读）。</summary>
        internal static bool IsPiece(Card card) => card != null && card[(GameTag)3568] == 1;

        /// <summary>两艘船（不进任何池；它们本来就不可收集，这里再挡一道）。</summary>
        internal static bool IsShip(string id) => id == Battlecruiser || id == ExilesHope;

        /// <summary>等待发射的船不吃光环（读点在 Aura.Apply）：它只是占格待发射的实体，实机口径是场上光环不动它的基线
        /// （实测 game-2026_12_14_19_14_53-04 第 34 步：恶火 +1 攻光环在场，记录里船保持基线 1/1）。</summary>
        internal static bool IgnoresAura(IPlayable entity) =>
            entity is Minion m && m[PermanentMark] == 1 && IsShip(m.Card.Id);

        /// <summary>已记的配件张数（也就是这艘船到目前为止收了几张）。</summary>
        internal static int Pieces(Controller owner) => owner[PieceCount];

        /// <summary>已死配件的定义行攻击力总和；发射时写进船自己的攻击。</summary>
        internal static int Attack(Controller owner) => owner[AttackSum];

        /// <summary>已死配件的定义行生命值总和；发射时写进船自己的生命。</summary>
        internal static int Health(Controller owner) => owner[HealthSum];

        /// <summary>在场等待发射的那艘船（带 <see cref="PermanentMark"/> 的船卡随从）；没有就 null。
        /// 变走了的船（被变形、回手）卡面不再是船卡，这里就找不到——账还在，下一张配件死去再召。</summary>
        internal static Minion WaitingShip(Controller owner) =>
            owner == null ? null : owner.BoardZone.FirstOrDefault(m => m[PermanentMark] == 1 && IsShip(m.Card.Id));

        /// <summary>「If you're building a Starship」：账上至少一张配件（发射清账，所以正在攒第二艘时它又为真）。</summary>
        internal static bool Building(Controller owner) => owner[PieceCount] > 0;

        /// <summary>这局发射过星舰没有（「Transforms if you launched a Starship this game」，一局一直为真）。</summary>
        internal static bool LaunchedThisGame(Controller owner) => owner[Launched] != 0;

        /// <summary>发射的费用：Wiki「paying 5 mana」。联赛里没有改它的卡，留这个口子。</summary>
        internal static int LaunchCost(Controller owner) => 5;

        /// <summary>
        /// 一批随从死去之后调用（两个死亡结算点，同注能）：一张是配件，就把它的定义行攻血和 dbfId 记进它主人的账，
        /// 然后让船跟上——在场等待的就累加，不在场就召一艘（带账上全部配件，占它死时的那个位子；满场不召，
        /// 只记账）。statsAtDeath 参数照旧传入（两个结算点的签名不动），不再使用：船记的是定义行基线值，
        /// 直接读卡，不读死时的加成值（记录 game-2026_12_14_19_14_53-04 第 21/22 步：7/7 死 → 1/1 船）。
        /// 照主人记，不管死在哪边的场上。
        /// </summary>
        internal static void AfterMinionDeaths(Game game, System.Collections.Generic.IEnumerable<Minion> dead,
            System.Collections.Generic.IReadOnlyDictionary<int, (int Attack, int Health)> statsAtDeath)
        {
            if (dead == null) return;
            foreach (Minion minion in dead)
            {
                if (!IsPiece(minion.Card)) continue;
                var owner = minion.Controller;
                int attack = minion.Card.ATK, health = minion.Card.Health;
                owner[PieceCount]++;
                owner[AttackSum] += attack;
                owner[HealthSum] += health;
                int slot = owner[PieceCount] - 1;
                if (slot < PieceSlots) owner[(GameTag)((int)PieceBase + slot)] = minion.Card.AssetId;
                // 近似：只有十二个槽（简报定的），多出来的配件数值照记、发射效果认不到它。
                var waiting = WaitingShip(owner);
                if (waiting != null)
                {
                    // 已在场的船：这一张累上去（同一艘实体，不新召）。读 _modifiedATK/_modifiedHealth 而不是
                    // AttackDamage/BaseHealth——后者含光环贡献，+= 会把它烤死进基线里。
                    waiting.AttackDamage = (waiting._modifiedATK ?? waiting.Card.ATK) + attack;
                    waiting.BaseHealth = (waiting._modifiedHealth ?? waiting.Card.Health) + health;
                }
                else if (!owner.BoardZone.IsFull)
                    SummonWaitingShip(game, owner, minion.LastBoardPosition);
            }
        }

        /// <summary>
        /// 召出在场等待发射的船（首个配件死去、或者等待的船不在场时下一张配件死去）。安静上场：不走
        /// <see cref="Generic.SummonBlock"/> 的召唤触发，也不进 <see cref="Game.SummonedMinions"/>——记录第 21/22 步里
        /// 同批的安保自动机没有为船的进场 +1/+1，船的进场对「whenever you summon」不存在。占死掉配件的位子
        /// （<see cref="Minion.LastBoardPosition"/>，照重生 ResolveReborns 的写法夹进槽位），召唤失调照普通随从。
        /// 不在这里刷光环：这个召唤跑在 GraveYard 的死亡批里、<c>DeadMinions.Clear()</c> 之前，批内刷光环若把谁算死
        /// 会被那次 Clear 抹掉（引擎自己的 AuraUpdate 都在 GraveYard 窗口外——清理循环的开头和结尾）；船的光环
        /// 由同一轮清理自己的结尾 AuraUpdate 补上。
        /// </summary>
        private static void SummonWaitingShip(Game game, Controller owner, int position)
        {
            var ship = (Minion)Entity.FromCard(owner, Cards.FromId(ShipCard(owner)));
            ship[PermanentMark] = 1;
            // 先写攻血再进场：船带着账上全部配件的基线总和上场（Breakdance 舞者的写法）。
            ship.AttackDamage = Attack(owner);
            ship.BaseHealth = Health(owner);
            var from = game.History ? (game.PowerHistory.Full.Count, game.PowerHistory.Last.Count) : default;
            owner.BoardZone.Add(ship, Math.Min(position, owner.BoardZone.SlotCount), applyEntrySetters: true);
            if (game.History && !game.PowerHistory.PublishCreatedInPlay(ship, from))
                game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(ship));
        }

        /// <summary>现在能不能发射：轮到本方、对局照常、无挂起选择、没有悬着的效果，至少记了一张配件、法力够，
        /// 有等待的船在场（发射顶替它，不用空格）或者战场没满（合体随从要有位子进来）。</summary>
        internal static bool CanLaunch(Controller owner)
        {
            return owner != null && owner.Game.CurrentPlayer == owner && owner.Game.State == State.RUNNING
                && owner.Game.Step == Step.MAIN_ACTION && owner.Game.Player1.Choice == null && owner.Game.Player2.Choice == null
                && !owner.Game.Resolution.HasSuspendedEffect
                && owner[PieceCount] > 0 && owner.RemainingMana >= LaunchCost(owner)
                && (WaitingShip(owner) != null || !owner.BoardZone.IsFull);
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
        /// 发射：付 5 费（照打出的牌付费用那一条路），等待发射的船离场（不是死亡：Reset 后进 setaside，
        /// <see cref="Generic.RemoveMinionFromGame"/>；复活效果找不到它），合体随从按它的位子召唤进场（0/0 的定义行，
        /// 账上的总和写进它自己的攻血，Breakdance 舞者的写法，写完再召唤，伤害治疗从此对着新数值），再把每个记了账的
        /// 配件的发射效果照死亡顺序、以船为来源结算——这时等待的船已经离场，发射效果数「其他友方随从」看不到它——
        /// 最后置「这局发射过」、清账（下一张死掉的配件开一艘新船）、变换「发射后变身」的卡。满场也能发射：
        /// 船被顶替，不用空格。
        /// </summary>
        internal static bool Launch(Controller owner)
        {
            if (!CanLaunch(owner)) return false;
            var game = owner.Game;
            int attack = Attack(owner), health = Health(owner), cost = LaunchCost(owner);
            var waiting = WaitingShip(owner);
            int position = waiting == null ? -1 : waiting.ZonePosition;
            var ship = (Minion)Entity.FromCard(owner, Cards.FromId(ShipCard(owner)));
            if (game.History)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, owner.Id, ship.Card.Id, -1, 0));
            game.Facts.AcceptPlayerAction(ship);
            owner.NumOptionsPlayedThisTurn++;
            // 费用照打出的牌付（CostRules.CommitPayment 付的也是 Generic.SpendMana 这一个；这里船做支付记录的来源）。
            Generic.SpendMana(owner, ship, cost);
            if (waiting != null) Generic.RemoveMinionFromGame(waiting);
            // 先写攻血再召唤：船进场时带着合体后的数值，进场触发和它们中间的死亡结算看到的都是它
            // （0/0 进场会在那些结算里被当成已死，审查时改）。
            ship.AttackDamage = attack;
            ship.BaseHealth = health;
            Generic.SummonBlock(game, ship, position, null);
            // 记了账的配件的「Also triggers on launch」，照死亡顺序、以船为来源（船进场是替补位子：
            // 有等待的船时它刚腾出自己的格子，没有时 CanLaunch 查过战场没满，SummonBlock 不会撞 ZoneException）。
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
