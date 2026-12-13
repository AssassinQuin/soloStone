using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 「在你发现一张牌后」的规则场景（机制在引擎的 Actions/DiscoverRules.cs，事件在发现完成的收口
// DiscoverRealRules.Completed 里发；游侠斥候自己的卡面场景在 Cards/GDB_841.cs）。正反两面：
// 发现完成发一次、带着选中的那张牌；不是发现的选择不发；选完直接上战场的发现照发；
// 只认自己人的发现；「刷新」的伪发现不发；EffectContext.Discover 开的选择（加尔鲁什的礼物、
// 古尔丹的礼物、潮池学徒那一路）按发现记、照发；「发现完成的牌减（1）费」的宝库闯入者（TLC_483）
// 走这同一个事件，两面都钉。
// 发现的供选牌每场都摆成固定的三张（CreateChoiceCards 就是 DiscoverTask 开选择走的引擎路径），池子不参与。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class AfterDiscoverProof
{
    private const string Wisp = MechanicProof.Wisp;
    private const string Boar = MechanicProof.Boar;
    private const string Raptor = MechanicProof.Raptor;
    private const string Grunt = MechanicProof.Taunt;
    private const string Vault = "TLC_483";

    [GroupProof("after-discover")]
    internal static void Run()
    {
        APickedDiscoverRaisesOnceWithThePickedCard();
        AChoiceThatIsNotADiscoverRaisesNothing();
        ASummonDiscoverRaisesAllTheSame();
        OnlyYourOwnDiscoversRaise();
        TheDiscovererCountsNotThePickedCardsOwner();
        TheRefreshPseudoDiscoverRaisesNothing();
        TheEffectContextDiscoverRaises();
        TheVaultDiscountRunsThroughTheTrigger();
    }

    // 手写的监听器，挂在不在场上的实体上（zone 摘除的坑，写法同 TitanProof.NotASpell）。
    private sealed class Recorder
    {
        public int Raised;
        public long LastSenderId;
        public Trigger Arm(Controller player, TriggerSource source) =>
            new Trigger(TriggerType.AFTER_DISCOVER)
            {
                TriggerSource = source,
                SingleTask = new CustomTask((g, c, s, t, k) => { Raised++; LastSenderId = t?.Id ?? 0; })
            }.Activate(Entity.FromCard(player, Cards.FromId(Wisp)));
    }

    // 开一个发现：供选的三张摆成固定的，source 是场上的一个实体；discover 为 false 就不标记为发现
    // （HistoryDiscoverId 是 Choose.ChoicePick 判断「这是发现」的依据，和打出的发现同一条路）。
    private static IPlayable[] OpenDiscover(Game game, Controller player, IEntity source, ChoiceAction action,
        bool discover, params string[] offers)
    {
        Check(Generic.CreateChoiceCards.Invoke(player, source, null, ChoiceType.GENERAL, action,
                offers.Select(Cards.FromId).ToArray(), null),
            "the choice opened with " + string.Join(", ", offers));
        Console.WriteLine($"  offers: {string.Join(", ", player.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id))}");
        if (discover) game.Facts.MarkDiscover(player);
        return player.Choice.Choices.Select(id => (IPlayable)game.IdEntityDic[id]).ToArray();
    }

    // 发现完成：事件恰好一次，sender 是选中的那张（选中照常进手）。
    private static void APickedDiscoverRaisesOnceWithThePickedCard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var rec = new Recorder();
        var listener = rec.Arm(player, TriggerSource.ALL);
        var source = LeagueCardsProof.Summon(player, Wisp);
        OpenDiscover(game, player, source, ChoiceAction.HAND, true, Boar, Raptor, Grunt);
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Boar);
        Check(rec.Raised == 1, $"a completed Discover raises the event exactly once: {rec.Raised}");
        Check(rec.LastSenderId == picked.Id, $"the sender is the picked card: {rec.LastSenderId} vs {picked.Id}");
        Check(MechanicProof.Hand(player).Contains(Boar), "the picked card landed in the hand as usual: "
            + string.Join(", ", MechanicProof.Hand(player)));
        listener?.Remove();
    }

    // 反面：不是发现的选择（没有 HistoryDiscoverId）不发事件，选中的牌照常进手。
    private static void AChoiceThatIsNotADiscoverRaisesNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var rec = new Recorder();
        var listener = rec.Arm(player, TriggerSource.ALL);
        var source = LeagueCardsProof.Summon(player, Wisp);
        OpenDiscover(game, player, source, ChoiceAction.HAND, false, Boar, Raptor, Grunt);
        MechanicProof.Answer(game, player, p => p.Card.Id == Raptor);
        Check(rec.Raised == 0, $"a plain choice (not a Discover) raises no event: {rec.Raised}");
        Check(MechanicProof.Hand(player).Contains(Raptor), "the pick was delivered all the same: "
            + string.Join(", ", MechanicProof.Hand(player)));
        listener?.Remove();
    }

    // 选完直接上战场的发现（ChoiceAction.SUMMON）也是发现完成，照发。
    private static void ASummonDiscoverRaisesAllTheSame()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var rec = new Recorder();
        var listener = rec.Arm(player, TriggerSource.ALL);
        var source = LeagueCardsProof.Summon(player, Wisp);
        OpenDiscover(game, player, source, ChoiceAction.SUMMON, true, Boar, Raptor, Grunt);
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Grunt);
        Check(rec.Raised == 1, $"a Discover whose pick is summoned raises the event: {rec.Raised}");
        Check(rec.LastSenderId == picked.Id, $"the sender is the summoned pick: {rec.LastSenderId} vs {picked.Id}");
        Check(picked.Zone == player.BoardZone, $"the pick is on the board: {picked.Zone?.Type}");
        listener?.Remove();
    }

    // 只认自己人的发现：对面的发现不发（TriggerSource.FRIENDLY），自己的发。
    private static void OnlyYourOwnDiscoversRaise()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var rec = new Recorder();
        var listener = rec.Arm(player, TriggerSource.FRIENDLY);
        int handBefore = foe.HandZone.Count;

        OpenDiscover(game, foe, foe.Hero, ChoiceAction.HAND, true, Boar, Raptor, Grunt);
        MechanicProof.Answer(game, foe, p => p.Card.Id == Boar);
        Check(rec.Raised == 0, $"the opponent's Discover raises nothing on this side: {rec.Raised}");
        Check(foe.HandZone.Count == handBefore + 1, $"the opponent still got their pick: {foe.HandZone.Count} was {handBefore + 1}");

        var source = LeagueCardsProof.Summon(player, Wisp);
        OpenDiscover(game, player, source, ChoiceAction.HAND, true, Boar, Raptor, Grunt);
        MechanicProof.Answer(game, player, p => p.Card.Id == Boar);
        Check(rec.Raised == 1, $"my own Discover does raise it: {rec.Raised}");
        listener?.Remove();
    }

    // 「刷新」的伪发现不发：万能钥匙（JAIL_319）的发现里选了刷新那张（JAIL_319t，供选牌的最后一个），
    // 发现重开一遍，事件不发（ResolutionScheduler.ResumeEffect 的 IsRefresh 把这一支排除在事件外）；
    // 重开后选了一张普通法术才发一次，带着选中的那张。这是挂起配方自己的路（挂起的发现经 ResumeEffect 回答）。
    private static void TheRefreshPseudoDiscoverRaisesNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var rec = new Recorder();
        var listener = rec.Arm(player, TriggerSource.ALL);
        MechanicProof.SetHand(player, "JAIL_319");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, "JAIL_319"));
        Check(MechanicProof.PendingOptions(game, player) > 0, "the Skeleton Key discovers");
        Check(MechanicProof.Answer(game, player, p => p.Card.Id == "JAIL_319t").Card.Id == "JAIL_319t",
            "the refresh offer is among the choices");
        Check(rec.Raised == 0, $"picking the refresh offer raises no event: {rec.Raised}");
        Check(MechanicProof.PendingOptions(game, player) > 0, "the refresh reopens the discover");
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id != "JAIL_319t");
        Check(picked.Card.Id != "JAIL_319t", "the reopened discover offers a spell to pick");
        Check(rec.Raised == 1, $"the spell pick after the refresh is a Discover completed: {rec.Raised}");
        Check(rec.LastSenderId == picked.Id, $"the sender is the picked spell: {rec.LastSenderId} vs {picked.Id}");
        listener?.Remove();
    }

    // 「你发现」的「你」是发现的人，不是选中的那张牌的主人：发现选中的是对面手里的原实体
    // （癫狂公爵西塔尔换牌的第二段），自己的监听器照收，事件带着选中的那张
    // （Actions/DiscoverRules.Complete 把发现者记进 EventSource，触发按它判 FRIENDLY_EVENT_SOURCE；
    // 按选中那张牌的主人判的 FRIENDLY 不响，两样各挂一个监听器）。
    private static void TheDiscovererCountsNotThePickedCardsOwner()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var rec = new Recorder();
        var listener = rec.Arm(player, TriggerSource.FRIENDLY_EVENT_SOURCE);
        var byOwner = new Recorder();
        var ownerListener = byOwner.Arm(player, TriggerSource.FRIENDLY);
        LeagueCardsProof.SetHand(game, foe, Boar);
        var source = LeagueCardsProof.Summon(player, Wisp);
        // 现有实体选择（LeagueChoices 同一条路）：选项是对面手里那张牌的原实体。
        Check(Generic.CreateChoice.Invoke(player, source, ChoiceType.GENERAL, ChoiceAction.STACK,
                foe.HandZone.Select(p => p.Id).ToList()),
            "the choice over the opponent's card opened");
        game.Facts.MarkDiscover(player);
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Boar);
        Check(rec.Raised == 1, $"a friendly discover of an opponent-owned card raises the event: {rec.Raised}");
        Check(rec.LastSenderId == picked.Id, $"the sender is the picked card: {rec.LastSenderId} vs {picked.Id}");
        Check(picked.Controller == foe, "the picked card stayed the opponent's");
        Check(byOwner.Raised == 0, $"a listener judged by the picked card's owner does not fire: {byOwner.Raised}");
        ownerListener?.Remove();
        listener?.Remove();
    }

    // EffectContext.Discover 开的选择（加尔鲁什的礼物 GIFT_07、古尔丹的礼物 GIFT_11、潮池学徒 VAC_304
    // 的那一路：开选择写在卡自己的任务里，标记由 EffectContext.Discover 做——league-discover-event 的扫描
    // 把这一路单列）：选完发一次事件，带着选中的那张。
    private static void TheEffectContextDiscoverRaises()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var rec = new Recorder();
        var listener = rec.Arm(player, TriggerSource.ALL);
        var source = LeagueCardsProof.Summon(player, Wisp);
        new EffectContext(game, player.Id, source.Id).Discover(
            new[] { Cards.FromId(Boar), Cards.FromId(Raptor), Cards.FromId(Grunt) }, ChoiceAction.HAND);
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Boar);
        Check(rec.Raised == 1, $"an EffectContext.Discover choice completes as a Discover: {rec.Raised}");
        Check(rec.LastSenderId == picked.Id, $"the sender is the picked card: {rec.LastSenderId} vs {picked.Id}");
        Check(MechanicProof.Hand(player).Contains(Boar), "the picked card landed in the hand as usual: "
            + string.Join(", ", MechanicProof.Hand(player)));
        listener?.Remove();
    }

    // 「发现完成的牌减（1）费」的宝库闯入者（TLC_483）挂在同一个事件上（原来硬接在 DiscoverRealRules.Completed 的
    // 那段循环挪到了卡自己的声明里）：选中进手时是印费减 1；两面都挂两份就减 2；事件不消耗，下一次发现照减。
    private static void TheVaultDiscountRunsThroughTheTrigger()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Vault);
        var source = LeagueCardsProof.Summon(player, Wisp);

        OpenDiscover(game, player, source, ChoiceAction.HAND, true, Boar, Raptor, Grunt);
        var first = (IPlayable)MechanicProof.Answer(game, player, p => p.Card.Id == Raptor);
        Check(first.Cost == Cards.FromId(Raptor).Cost - 1, $"the picked card entered the hand at (1) less: {first.Cost} vs printed {Cards.FromId(Raptor).Cost}");

        LeagueCardsProof.Summon(player, Vault);
        OpenDiscover(game, player, source, ChoiceAction.HAND, true, Boar, Raptor, Grunt);
        var second = (IPlayable)MechanicProof.Answer(game, player, p => p.Card.Id == Grunt);
        Check(second.Cost == Cards.FromId(Grunt).Cost - 2, $"with two vaults up the discount stacks: {second.Cost} vs printed {Cards.FromId(Grunt).Cost}");

        OpenDiscover(game, player, source, ChoiceAction.HAND, true, Boar, Raptor, MechanicProof.Ogre);
        var third = (IPlayable)MechanicProof.Answer(game, player, p => p.Card.Id == MechanicProof.Ogre);
        Check(third.Cost == Cards.FromId(MechanicProof.Ogre).Cost - 2, $"the vaults keep working on the next Discover: {third.Cost} vs printed {Cards.FromId(MechanicProof.Ogre).Cost}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
