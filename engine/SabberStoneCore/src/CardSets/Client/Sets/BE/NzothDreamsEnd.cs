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
            card.Implemented = true; card.ExcludeFromLegacyRandomPools = true; card.ConsumesHistory = true;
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
                    // 两次触发都做完才结算死亡（负责人的对局 2026-12-11 第 3、1 局的日志）：自爆绵羊被自己第一下炸到 0 血以下，
                    // 第二次触发照样做，死亡结算时它自己的亡语是第三下。中间不结算，所以也不按「已经死了」跳过第二次，它还在场上。
                    for (int i = 0; i < 2 && target?.Zone == c.BoardZone; i++) {
                        new ActivateDeathrattleTask(EntityType.TARGET).Process(g,c,g.IdEntityDic[stack.Number2],target);
                        g.ProcessTasks();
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
        private static void Token(Card card) { card.Implemented = true; card.ExcludeFromLegacyRandomPools = true; }
        [StandardCard("BE_017t6e",135608)]
        internal static void Domain(Card card) {
            Token(card);
            card.Power = new Power { Enchant = new Enchant(GameTag.DEATHRATTLE,EffectOperator.SET,1),
                DeathrattleTask = new DamageTask(2,EntityType.OP_MINIONS) };
        }
    }
}
