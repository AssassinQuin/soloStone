// 恩佐斯，梦境之末（BE_017）的四个技能与衍生物：召唤/大军/领域/操纵挂在 OldGodRules.Recipe，落位与掩码走古神规则；
// 卡文件只声明 Power 与技能池（挂钩点 [StandardCard]，注册见 LeagueCardAttribute 反射）。
using SabberStoneCore.Identity;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class NzothDreamsEnd
    {
        internal const int DbfId = 128389;
        internal static OfflinePoolFilter Filter() => OfflinePoolFilter.Discover(type:CardType.MINION,minCost:5,keyword:GameTag.DEATHRATTLE);
        [OfflinePool("BE_017",DbfId)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("5-plus-deathrattle",Filter(),new[] { "NEUTRAL" }, destination: PoolDestination.Summon) };
        [StandardCard("BE_017",DbfId)]
        internal static void Configure(Card card) {
            _ = Abilities;
 card.Implemented = true; card.ConsumesHistory = true;
            ActivatableRules.Declare(card);   // ACTIVATABLE_MINION：对手回合被召唤进场也即醒（Actions/ActivatableRules 的证据注）
            card.Power = new Power { Aura = new AdaptiveCostEffect(s => OldGodRules.DeathrattleSummons(s.Controller)) };
        }
        internal static readonly SuspendableTask Abilities = OldGodRules.Recipe("engine/old-god/nzoth/v1",
            OldGodRules.Branch("engine/old-god/nzoth/call/v1",0,
                new DiscoverThenContinueTask(Filter(),recipeDbfId:DbfId),
                OldGodRules.Power((g,c,s,t,stack) => {
                    var chosen = stack.Playables.LastOrDefault();
                    if (chosen == null) return;
                    var ability = g.IdEntityDic[stack.Number2];
                    c.SetasideZone.Remove(chosen);
                    // 召唤落在恩佐斯（s，激活的本体）身旁的右侧一格，不是场尾（零售；重演库两局独立复现：
                    // 16_19_43_12-28 第 28 步、14_19_14_53-17 第 29 步——恩佐斯在格 N、被召唤的亡语随从在 N+1）。
                    // C'ThunRules 的狂热者同一条 beside 路，这里单只、不越过本体位。summoner 仍是技能实体
                    //（Number2，其余分支的既有口径），位置读的是本体。
                    int position = s is Minion body && body.Zone == c.BoardZone ? body.ZonePosition + 1 : -1;
                    if (!c.BoardZone.IsFull) Generic.SummonBlock(g,(Minion)chosen,Math.Min(position,c.BoardZone.SlotCount),ability);
                    else chosen[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
                })),
            OldGodRules.Branch("engine/old-god/nzoth/army/v1",1,
                OldGodRules.Power((g,c,s,t,stack) => {
                    var dead = g.HistoryFacts.Query.Deaths().Where(f => f.ControllerId == c.Id && f.Definition.ReadDefinition().Deathrattle)
                        .GroupBy(f => CardIdentity.OfDbf(f.DbfId)).Select(group => group.First().Definition.Materialize()).OrderBy(card => card.AssetId).ToList();
                    var ctx = new EffectContext(g,c.Id,stack.Number2);
                    for (int i = 0; i < 4 && dead.Count > 0 && !c.BoardZone.IsFull; i++) {
                        int pick = g.Random.Next(dead.Count); var card = dead[pick]; dead.RemoveAt(pick); ctx.Summon(card);
                        g.DeathProcessingAndAuraUpdate();
                    }
                })),
            OldGodRules.Branch("engine/old-god/nzoth/domain/v1",2,
                OtherTarget(),OldGodRules.Power((g,c,s,t,stack) => {
                    if (stack.Playables.LastOrDefault() is Minion target)
                        Generic.AddEnchantmentBlock(g,Cards.FromId("BE_017t6e"),g.IdEntityDic[stack.Number2],target);
                },targeted:true)),
            OldGodRules.Branch("engine/old-god/nzoth/mastery/v1",3,
                OtherTarget(true),OldGodRules.Power((g,c,s,t,stack) => {
                    var target = stack.Playables.LastOrDefault();
                    // 两次触发都做完才结算死亡（负责人的对局日志）：自爆绵羊被自己第一下炸到 0 血以下，
                    // 第二次触发照样做，死亡结算时它自己的亡语是第三下。中间不结算，所以也不按「已经死了」跳过第二次，它还在场上。
                    for (int i = 0; i < 2 && target?.Zone == c.BoardZone; i++) {
                        var before = c.BoardZone.Select(m => m.Id).ToArray();
                        var inHands = new[] { c.HandZone, c.Opponent.HandZone }.SelectMany(h => h.Select(e => e.Id)).ToArray();
                        new ActivateDeathrattleTask(EntityType.TARGET).Process(g,c,g.IdEntityDic[stack.Number2],target);
                        g.ProcessTasks();
                        // 操纵激活的亡语召唤落在亡语主右侧一格，不是任务自带的场尾：与召唤分支同一条 beside 公式，锚点是被
                        // 操纵的目标。重演库可观测的操纵召唤里 20 处如此（12_30 第 180 步 TIME_872 落 TTN_700 右侧一格；
                        // 12_14_22_03 第 44 步恐龙统领拉回的弃牌恩佐斯落 UNG_830 右侧，5/7 衍生物与 5/5 本体可辨；
                        // 12_18 第 8 步、12_30 第 36/137/155 步全在目标 N+1，没有一处落激活者右侧），仅 12_14_22_03 第 49 步
                        // 一处落在 N+2；唯一成类的外例是从手牌召唤的（12_20_10_32_41-60 第 137 步显眼的诱饵落场尾），
                        // 按「从手牌召出按打出场尾」处理不搬（inHands 是触发前的手牌快照，召出的那张已离手，只能在这里认）。
                        // 死亡结算前目标还在场上才搬：锚没了就留在任务自己的落位。搬移用 Swap 逐格换位
                        //（MoveTo 是插入语义，对已在场的实体会重复插入）。
                        if (target.Zone != c.BoardZone) continue;
                        int slot = target.ZonePosition;
                        foreach (var fresh in c.BoardZone.Where(m => !before.Contains(m.Id) && !inHands.Contains(m.Id)).ToArray())
                        {
                            int desired = Math.Min(++slot, c.BoardZone.Count - 1);
                            while (fresh.ZonePosition != desired)
                                c.BoardZone.Swap(c.BoardZone[desired], fresh);
                        }
                    }
                },targeted:true)));
        private static SelectEntityThenContinueTask OtherTarget(bool deathrattle = false) => new SelectEntityThenContinueTask(
            new SelectorSpec(deathrattle ? SelectorSource.DeathrattleBoard : SelectorSource.Board,SelectorSide.Friendly,cardType:CardType.MINION,excludePlayTarget:true));
        [StandardCard("BE_017t3",128398)]
        internal static void Token0(Card card) => Token(card);
        [StandardCard("BE_017t5",129205)]
        internal static void Token1(Card card) => Token(card);
        [StandardCard("BE_017t6",129210)]
        internal static void Token2(Card card) => Token(card);
        [StandardCard("BE_017t4",129215)]
        internal static void Token3(Card card) => Token(card);
 private static void Token(Card card) { card.Implemented = true; }
        [StandardCard("BE_017t6e",135608)]
        internal static void Domain(Card card) {
            Token(card);
            card.Power = new Power { Enchant = new Enchant(GameTag.DEATHRATTLE,EffectOperator.SET,1),
                DeathrattleTask = new DamageTask(2,EntityType.OP_MINIONS) };
        }
    }
}
