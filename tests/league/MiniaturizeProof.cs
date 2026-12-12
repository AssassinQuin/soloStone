using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 微型化、巨型化（Actions/OnPlayRules）的规则，一条一个场景；规则出处写在 OnPlayRules 的说明里，最后一段是冒烟局。
// 三张卡的数值在 tests/league/Cards/。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MiniaturizeProof
{
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    private const string Tigress = "TOY_811";       // 绒绒虎：3 费 3/2
    private const string MiniTigress = "TOY_811t";
    private const string Skater = "TOY_375";        // 滑冰元素：5 费 3/4
    private const string MiniSkater = "TOY_375t";
    private const string Growfin = "MIS_307";       // 水宝宝鱼人：1 费 1/1，巨型化
    private const string Gigantic = "MIS_307t1";
    private const string Tinyfin = "MIS_307t";

    [GroupProof("miniaturize")]
    internal static void Run()
    {
        PlayedFromHandAddsTheMini();
        SummonedDoesNotAdd();
        TheMiniHasNoMiniaturize();
        Gigantify();
        TinyfinCopiesTheStats();
        NearlyFullBoard();
        Smoke();
    }

    // 从手牌打出以后，微型版加进手里，落在原来的位置；被召唤的不加。
    private static void PlayedFromHandAddsTheMini()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Wisp, Tigress, MechanicProof.Ogre);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Tigress));
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Wisp, MiniTigress, MechanicProof.Ogre }),
            "playing it adds the Mini where the card was in hand: " + string.Join(",", MechanicProof.Hand(player)));
        var mini = MechanicProof.InHand(player, MiniTigress);
        Check(mini.Cost == 1 && mini[GameTag.ATK] == 1 && mini[GameTag.HEALTH] == 1 && mini[GameTag.RUSH] == 1
            && mini[GameTag.LIFESTEAL] == 1 && mini[GameTag.DIVINE_SHIELD] == 1,
            $"the Mini is a 1-cost 1/1 with Rush, Lifesteal and Divine Shield: {mini.Cost} mana, {mini[GameTag.ATK]}/{mini[GameTag.HEALTH]}");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Tigress && player.RemainingMana == 0,
            "the Mini costs nothing: the card itself was the only thing paid for");
    }

    private static void SummonedDoesNotAdd()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Wisp);
        LeagueCardsProof.Summon(player, Tigress);
        LeagueCardsProof.Summon(player, Growfin);
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Wisp }), "a summoned one adds nothing");
    }

    private static void TheMiniHasNoMiniaturize()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MiniTigress, MechanicProof.Wisp);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MiniTigress));
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Wisp }), "the Mini has no Miniaturize: nothing is added");
    }

    // 巨型化同微型化：加的是 8 费 8/8 的那一版。
    private static void Gigantify()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Wisp, Growfin, MechanicProof.Ogre);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Growfin));
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Wisp, Gigantic, MechanicProof.Ogre }),
            "Gigantify adds the Gigantic version where the card was: " + string.Join(",", MechanicProof.Hand(player)));
        var gigantic = MechanicProof.InHand(player, Gigantic);
        Check(gigantic.Cost == 8 && gigantic[GameTag.ATK] == 8 && gigantic[GameTag.HEALTH] == 8, $"the Gigantic version is 8 mana 8/8: {gigantic.Cost} mana, {gigantic[GameTag.ATK]}/{gigantic[GameTag.HEALTH]}");
    }

    // 水宝宝鱼人的战吼：鱼人宝宝带突袭，在本随从右边，攻血照本随从当时的。
    private static void TinyfinCopiesTheStats()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Growfin);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Growfin));
        var growfin = player.BoardZone.Single(m => m.Card.Id == Growfin);
        var tiny = player.BoardZone.Single(m => m.Card.Id == Tinyfin);
        Check(tiny.AttackDamage == 1 && tiny.BaseHealth == 1 && tiny[GameTag.RUSH] == 1 && tiny.ZonePosition == growfin.ZonePosition + 1,
            $"the Tinyfin is 1/1 with Rush, right of Growfin: {tiny.AttackDamage}/{tiny.BaseHealth}, positions {growfin.ZonePosition} and {tiny.ZonePosition}");
        MechanicProof.SetHand(player, Gigantic);
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Gigantic));
        var big = player.BoardZone.Single(m => m.Card.Id == Tinyfin && m.BaseHealth == 8);
        var first = player.BoardZone.Single(m => m.Card.Id == Tinyfin && m.BaseHealth == 1);
        Check(big.AttackDamage == 8 && big.BaseHealth == 8 && first.AttackDamage == 1 && first.BaseHealth == 1,
            $"the Gigantic one summons an 8/8 Tinyfin and leaves the first one alone: {big.AttackDamage}/{big.BaseHealth}, {first.AttackDamage}/{first.BaseHealth}");
    }

    // 场面六个的时候打出来是第七个，没有格子给鱼人宝宝；巨型版照样加。场面满了打不出来。
    private static void NearlyFullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Growfin);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Growfin));
        Check(player.BoardZone.Count == 7 && player.BoardZone.All(m => m.Card.Id != Tinyfin), "with six minions up it is played as the seventh: no room for the Tinyfin, no error");
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Gigantic }), "the Gigantic version is still added");

        MechanicProof.SetHand(player, Growfin);
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Growfin)).Length == 0, "with the board full it cannot be played");
    }

    // 冒烟：三张卡加经典牌，贪心策略打对镜子。局局打完，三张都被打出过；微型版、巨型版进过手。
    private static void Smoke()
    {
        var added = new HashSet<string>();
        var ids = new[] { Tigress, Growfin, Skater };
        var run = MechanicProof.Smoke("miniaturize", ids.Concat(MechanicProof.Classics.Take(12)).ToArray(), (game, task, smoke) => {
            for (int side = 0; side < 2; side++)
                foreach (var card in (side == 0 ? game.Player1 : game.Player2).HandZone)
                    if (card.Card.Id == MiniTigress || card.Card.Id == Gigantic || card.Card.Id == MiniSkater) added.Add(card.Card.Id);
        });
        foreach (string id in ids) Check(run.Played.GetValueOrDefault(id) > 0, "the card was played: " + id);
        Check(added.Count > 0, "no Mini or Gigantic version reached a hand in the mirror games");
        Console.WriteLine($"  versions seen in hand: {string.Join(", ", added.OrderBy(x => x, StringComparer.Ordinal))}");
    }
}
