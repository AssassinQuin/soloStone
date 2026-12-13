using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 大主教奈丽（GDB_846，引擎文件 Sets/League/GDB_846.cs）：3 费 3/4 的猎人传说德莱尼，
// 「战吼：将你的英雄技能替换为追踪（发现一张你牌库中的牌）。」
// 一张牌一组断言：卡表数值、技能衍生牌的数值、战吼换上追踪、用追踪是三个选项并等玩家选、选中的从牌库抽上来、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ExarchNaielleProof
{
    private const string Id = "GDB_846";
    private const string Tracking = "GDB_846hp";
    private const string Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor;

    [GroupProof("card-GDB_846")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Tracking);
        Numbers();
        TheBattlecryAndTracking();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.HUNTER && card.Rarity == Rarity.LEGENDARY && card[GameTag.CARDRACE] == 2 && card[GameTag.BATTLECRY] == 1,
            $"Exarch Naielle is a 3 mana 3/4 Hunter legendary Draenei (CARDRACE 2) with Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}");
        var tracking = Cards.FromId(Tracking);
        Check(tracking.Type == CardType.HERO_POWER && tracking.Cost == 1 && tracking.Text.Replace("<b>", "").Replace("</b>", "").Contains("Discover a card from your deck"),
            $"Tracking is a 1 mana Hero Power that discovers from the deck: {tracking.Type}, {tracking.Cost} mana, {tracking.Text}");
    }

    // 战吼换上追踪；用它开出三个选项（牌库里是 3/2、1/1 和小精灵三种牌），选 3/2，它从牌库进了手牌。
    private static void TheBattlecryAndTracking()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Raptor, Boar), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        Check(player.Hero.HeroPower.Card.Id != Tracking, "Tracking is not the Hero Power before the Battlecry");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.HeroPower.Card.Id == Tracking && player.RemainingMana == 7,
            $"the Battlecry put Tracking in the Hero Power slot: {player.Hero.HeroPower.Card.Id}, {player.RemainingMana} left");

        int deckBefore = player.DeckZone.Count;
        var use = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER
            && ReferenceEquals(t.Source ?? player.Hero.HeroPower, player.Hero.HeroPower));
        Check(use != null, "Tracking is offered");
        Check(game.Process(use), "using Tracking is accepted");
        Check(MechanicProof.PendingOptions(game, player) == 3, "Tracking waits for a choice among three offers: " + MechanicProof.PendingOptions(game, player));
        var picked = MechanicProof.Answer(game, player, p => p.Card.Id == Raptor);
        Check(picked.Card.Id == Raptor && player.HandZone.Any(c => c.Card.Id == Raptor) && player.DeckZone.Count == deckBefore - 1,
            $"the chosen Raptor is drawn from the deck: hand {string.Join(", ", MechanicProof.Hand(player))}, deck {player.DeckZone.Count} of {deckBefore}");
        Check(player.RemainingMana == 6, "Tracking cost 1 Mana Crystal: " + player.RemainingMana + " left");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER), "Tracking is used up for the turn");
    }

    private static void Smoke()
    {
        int used = 0;
        var run = MechanicProof.Smoke("naielle", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) => {
            if (task.PlayerTaskType == PlayerTaskType.HERO_POWER
                && (task.Source ?? task.Controller.Hero.HeroPower)?.Card.Id == Tracking) used++;
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Exarch Naielle was played in the smoke games");
        Console.WriteLine($"  Exarch Naielle was played {run.Played.GetValueOrDefault(Id)} times and Tracking was used {used} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
