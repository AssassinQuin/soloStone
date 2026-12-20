using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 鱼人之灾祸（ULD_172，引擎文件 Sets/League/ULD_172.cs，登记在 LeagueCards.cs）：3 费萨满法术，
// 「随机将所有随从变形成为鱼人。」
// 一张牌一组断言：有行为、卡表数值、两边的板都变且全是鱼人、场上人数不变、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class PlagueOfMurlocsProof
{
    private const string Id = "ULD_172";

    [GroupProof("card-ULD_172")]
    internal static void Run()
    {
        var card = Cards.FromId(Id);
        Check(card.Implemented && card.Power?.PowerTask != null, "Plague of Murlocs has a behaviour: a transform Power");
        Numbers();
        TransformsAllMinionsIntoMurlocs();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.SHAMAN
            && card.Rarity == Rarity.EPIC && card.Collectible,
            $"Plague of Murlocs is a 3 mana Shaman epic spell: {card.Cost} mana, collectible {card.Collectible}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Transform all minions into random Murlocs."), $"its text: {text}");
    }

    // 两边的板都变：我的小精灵 + 奥克、对方迅猛龙，变完后个个都是鱼人。
    private static void TransformsAllMinionsIntoMurlocs()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Count == 2 && foe.BoardZone.Count == 1, "the setup has three minions on two boards");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();

        var all = player.BoardZone.Concat(foe.BoardZone).ToArray();
        Check(all.Length == 3, $"the boards kept their minions: {all.Length}");
        Check(all.All(m => m[GameTag.CARDRACE] == (int)Race.MURLOC),
            $"every minion is a Murloc now: {string.Join(", ", all.Select(m => m.Card.Id))}");
        Check(all.All(m => m.Card.Type == CardType.MINION), "the replacements are minions");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("plague-of-murlocs", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Plague of Murlocs was played in the smoke games");
        Console.WriteLine("  Plague of Murlocs was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
