using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 邀请函信使（REV_377，引擎文件 Sets/League/REV_377.cs）：3 费 3/4 的中立普通随从，
// 「一张牌从另一个职业被置入你的手牌后，复制它。」
// 一张牌一组断言：卡表数值（3 费 3/4、中立、稀有）、不在场时不复制、外职业的牌进手复制一张（火球术）、
// 本职业的牌不复制（猎人秘术箭/猎人印记）、中性的牌不复制（小精灵）、复制出去的副本带着不再触发的标记
// （手牌里不会无限繁殖）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class REV_377Proof
{
    private const string Id = "REV_377";
    private const string ForeignSpell = "CS2_029";     // 火球术，法师（MechanicProof 经典牌）
    private const string OwnSpell = "CS2_084";         // 猎人印记，猎人（一号玩家的职业是 GameConfig 的默认猎人）
    private const string NeutralMinion = MechanicProof.Wisp;

    [GroupProof("card-REV_377")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        NoCopyBeforeItIsInPlay();
        ForeignClassCardIsCopied();
        OwnClassCardIsNotCopied();
        NeutralCardIsNotCopied();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 3
            && card[GameTag.HEALTH] == 4 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE,
            $"Invitation Courier is a 3 mana 3/4 neutral rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void AddToHand(Controller player, string id) =>
        Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(id)));

    // 信使不在场上：外职业的牌进手不复制。
    private static void NoCopyBeforeItIsInPlay()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player);
        game.DeathProcessingAndAuraUpdate();
        AddToHand(player, ForeignSpell);
        Check(player.HandZone.Count == 1 && player.HandZone[0].Card.Id == ForeignSpell,
            $"no copy while the Courier is not in play: {player.HandZone.Count} card(s)");
    }

    // 信使在场：一张法师的火球术进手，复制一张（正好两张，没有繁殖）。
    private static void ForeignClassCardIsCopied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player);
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.Summon(player, Id);
        AddToHand(player, ForeignSpell);
        Check(player.HandZone.Count == 2 && player.HandZone.All(c => c.Card.Id == ForeignSpell),
            $"a Fireball added to the hand is copied once: {player.HandZone.Count} cards");
        var copy = player.HandZone[1];
        Check(copy[InvitationCourier.CourierCopy] == 1,
            "the copy carries the do-not-retrigger mark (no infinite cascade)");
    }

    // 本职业（猎人）的牌进手：不复制。
    private static void OwnClassCardIsNotCopied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player);
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.Summon(player, Id);
        AddToHand(player, OwnSpell);
        Check(player.HandZone.Count == 1 && player.HandZone[0].Card.Id == OwnSpell,
            $"no copy for the player's own class: {player.HandZone.Count} card(s)");
    }

    // 中性的牌进手：不复制（职业less 的牌不算「从另一个职业」来的）。
    private static void NeutralCardIsNotCopied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player);
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.Summon(player, Id);
        AddToHand(player, NeutralMinion);
        Check(player.HandZone.Count == 1 && player.HandZone[0].Card.Id == NeutralMinion,
            $"no copy for a classless card: {player.HandZone.Count} card(s)");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("invitation-courier", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Invitation Courier was played in the smoke games");
        Console.WriteLine("  Invitation Courier was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
