using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 双刃斩击（TOY_400t3，dbf 102323）：0 费法术，初版印刷，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Twin Slice 页，2026-12-19 下载原页读过）：卡面
    /// 「Give your hero +1 Attack this turn. Add 'Second Slice' to your hand.」；补丁记录
    /// 「Patch 17.4.1.51510 (2020-06-18)」把 +1 改成 +2 并「Now costs 1 (Up from 0)」——0 费 +1 攻击
    /// 就是初版（Second Slice 同一刀：0 费 +1 改成 1 费 +2）；现代印制版 BT_175 是 1 费 +2。
    /// 「本回合 +1 攻击」走引擎现成的 +1 攻击附魔 HERO_10bpe（AddEnchantmentTask 挂到英雄：恶魔猎手
    /// 起手技能 HERO_10bp 用的同一个附魔，Enchant(Effects.Attack_N(1))、回合结束清）。AddEnchantmentTask
    /// 的字符串路径只在注册表里找卡，HERO_10bpe 在自带文件里、已经登记（Sets/Client/ClassHeroes.cs）。
    /// 这张印刷自己的附魔 TOY_400t3e 没有联赛行；语义与 HERO_10bpe 相同（都是「Your hero has +1 Attack
    /// this turn.」），只差附魔实体号——近似，按数量上报。
    /// 「Add 'Second Slice' to your hand」：衍生牌 Second Slice（TOY_400t3t，dbf 102326，0 费
    /// 「Give your hero +1 Attack this turn.」）在卡表（facts/league/source/cards.en.json）里存在，但
    /// tokens.txt 没列它，三份 facts 文件都没有它的行——引擎注册表里没有这张卡（Cards.FromId 返回 null）。
    /// 补行要走 tokens.txt 加卡、重新生成 facts（本轮不许动 facts），所以在这里按卡表行同值构造定义
    /// （id、dbf、费用、职业、名字、文本都取卡表）：不挂 [LeagueCard]、不进注册表，也不进任何池。
    /// 缺行的卡号已按数量上报（TOY_400t3t、TOY_400t6p、TOY_400t6p2、BT_601e 四张，本批各卡文件里有同名说明）。
    /// 构造的定义不进注册表，克隆表也查不到它；对局内克隆按实体复制、Card 是引用
    /// （Entity 拷贝构造里 Card = entity.Card），携带它的对局克隆、录制照常。
    /// 满手牌时「给的」按引擎的手牌上限路径烧掉（Generic.AddHandPhase，希希集的获取同一条路）。
    /// </summary>
    internal static class TwinSlice
    {
        internal const int DbfId = 102323;

        [LeagueCard("TOY_400t3", DbfId, Version = "e8e77d46d7b6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask(Slice) };
        }

        // 卡面两件事按先后：先给英雄 +1 攻击（本回合），再把手牌加一张第二刀。
        private static void Slice(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new AddEnchantmentTask("HERO_10bpe", EntityType.HERO).Process(game, controller, source, target, stack);
            Generic.AddHandPhase(controller, Entity.FromCard(controller, Cards.FromId("TOY_400t3t")));
        }
    }

    // 第二刀（TOY_400t3t，dbf 102326）：0 费恶魔猎手法术，卡表行原样；效果同主卡的前一半。
    // 原先行缺失时在本文件里构造定义（2026-12-19），行进了 tokens.txt 后转正规登记。
    internal static class SecondSlice
    {
        [LeagueCard("TOY_400t3t", 102326, Version = "b1d13898b615")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask("HERO_10bpe", EntityType.HERO) };
        }
    }
}
