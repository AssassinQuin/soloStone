using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 鼓动火焰（TTN_753，引擎文件 Sets/League/TTN_753.cs）：3 费的战士普通法术，
// 「对一个随从造成$5点伤害。锻造：然后造成$5点伤害，随机分配到所有敌方随从身上。」
// 一组断言：卡表数值（原版和锻造版，目标要求都是只能指定随从）、原版打一个随从 5 点、
// 手里花 2 费换成锻造版（同一张实体，没有打出）、锻造版先打目标 5 点再把 5 点分给其余
// 敌方随从（共 10 点都落在敌方随从身上，英雄不挨）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BellowingFlamesProof
{
    private const string Id = "TTN_753", Forged = "TTN_753t";
    private const string Ogre = MechanicProof.Ogre;       // 6 费 6/7
    private const string Taunt = MechanicProof.Taunt;     // 4 费 3/5 嘲讽

    [GroupProof("card-TTN_753")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Forged);
        Numbers();
        BaseDealsFiveToAMinion();
        ForgeUpgradesInHandForTwoMana();
        ForgedHitsThenSplits();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.WARRIOR
            && card.Rarity == Rarity.COMMON,
            $"Bellowing Flames is a 3 mana Warrior common spell: {card.Cost} mana");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Deal 5 damage to a minion.") && text.Contains("Forge: Then deal 5 damage split among all enemy minions."),
            $"its text: {text}");
        Check(card.ForgeTarget == Forged, $"its Forge target is the forged card: {card.ForgeTarget}");
        Check(card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET),
            "the base card requires a minion target");

        var forgedCard = Cards.FromId(Forged);
        Check(forgedCard.Type == CardType.SPELL && forgedCard.Cost == 3,
            $"the forged Bellowing Flames is still a 3 mana spell: {forgedCard.Cost} mana");
        string forgedText = System.Text.RegularExpressions.Regex.Replace(
            forgedCard.Text.Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(forgedText.Contains("Forged") && forgedText.Contains("Deal 5 damage to a minion, then deal 5 damage split among all enemy minions."),
            $"its text: {forgedText}");
        Check(forgedCard.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && forgedCard.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET),
            "the forged card requires a minion target too");
    }

    // 原版：对一个随从造成 5 点，恰好打死 3 血的嘲讽。
    private static void BaseDealsFiveToAMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, Taunt);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), taunt);
        game.DeathProcessingAndAuraUpdate();
        Check(taunt.Zone.Type == Zone.GRAVEYARD, "the 5 damage killed the 3 Health taunt");
        Check(player.Hero.Damage == 0 && foe.Hero.Damage == 0, "nothing else was touched");
    }

    // 手里花 2 费换成锻造版：同一张实体变成锻造版，没有打出（场上、墓地都没有）。
    private static void ForgeUpgradesInHandForTwoMana()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        var card = MechanicProof.InHand(player, Id);
        MechanicProof.Mana(player, 3);
        var task = MechanicProof.Find(player, PlayerTaskType.HAND_ACTION, card);
        Check(task is HandActionTask, "a Forge card in hand offers the hand action");
        Check(game.Process(task), "forging is accepted");
        var forged = MechanicProof.InHand(player, Forged);
        Check(forged.Id == card.Id && player.RemainingMana == 1,
            $"the card became the forged one in place and 2 mana was spent: {player.RemainingMana} mana left");
        Check(player.BoardZone.IsEmpty && player.GraveyardZone.IsEmpty, "forging does not play the card");
    }

    // 锻造版打奥格（6/7）：先 5 点，再把 5 点分给全部敌方随从——剩下的敌方随从（奥格和两只
    // 小精灵）合计恰好再吃 5 点；小精灵各 1 血必死，奥格把余下全吃掉也必死（5+3=8 ≥ 7）。
    private static void ForgedHitsThenSplits()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var ogre = LeagueCardsProof.Summon(foe, Ogre);
        var wispA = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        var wispB = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, Forged);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Forged), ogre);
        game.DeathProcessingAndAuraUpdate();
        Check(foe.BoardZone.IsEmpty, "the targeted hit and the split killed every enemy minion");
        // 分摊的第二段 5 点里，这只板只能吃下 4 点：两只小精灵各恰好 1（1 血死了不再中弹）、
        // 奥格把余下的 2 吃完（7 血），第五点没有活着的敌方随从可打，就地散掉——分摊的算术是
        // 「打在活着的随从身上」，不是「总数必须打满」。
        Check(ogre.Damage == 7 && wispA.Damage == 1 && wispB.Damage == 1,
            $"5 targeted on the Ogre plus the split's 4 absorbed: 7/1/1, the fifth point fizzled ({ogre.Damage}/{wispA.Damage}/{wispB.Damage})");
        Check(foe.Hero.Damage == 0, "the split goes to enemy minions only: the hero is untouched");
    }

    // 冒烟：它在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("bellowing-flames", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Bellowing Flames was played in the smoke games");
        Console.WriteLine($"  Bellowing Flames was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
