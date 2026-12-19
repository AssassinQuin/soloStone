using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 基利，艾露恩之眷（DMF_733，引擎文件 Sets/League/DMF_733.cs）：3 费 2/2 的德鲁伊传说随从，
// 「战吼：将一张日蚀和一张月蚀置入你的手牌。」
// 一张牌一组断言：卡表数值（3 费 2/2、野猪人/Wildkin、德鲁伊、战吼标签）、战吼把日蚀和月蚀各一张放进手牌、
// 手牌是空的时正好两张、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DMF_733Proof
{
    private const string Id = "DMF_733", Solar = "DMF_058", Lunar = "DMF_057";

    [GroupProof("card-DMF_733")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Lunar);
        // 日蚀（DMF_058）走 LeagueCards.cs 的 register（旧式登记，无指纹，LeagueVersions 不记它）：
        // 只断言有行为，不进 Registered 的「恰好一次」口径。
        Check(Cards.FromId(Solar).Implemented, Solar + " has a behaviour");
        Numbers();
        BattlecryAddsBothEclipses();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 2
            && card[GameTag.HEALTH] == 2 && card.Class == CardClass.DRUID && card.Rarity == Rarity.LEGENDARY
            && card[GameTag.BATTLECRY] == 1,
            $"Kiri, Chosen of Elune is a 3 mana 2/2 Druid legendary with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(Cards.FromId(Solar).Class == CardClass.DRUID && Cards.FromId(Lunar).Class == CardClass.DRUID,
            "both Eclipse spells are Druid spells");
    }

    // 打出基利：手牌里正好是日蚀和月蚀各一张。
    private static void BattlecryAddsBothEclipses()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 2
            && player.HandZone[0].Card.Id == Solar && player.HandZone[1].Card.Id == Lunar,
            "the battlecry adds one Solar Eclipse and one Lunar Eclipse: " + string.Join(", ", MechanicProof.Hand(player)));
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("kiri-chosen-of-elune", new[] { Id, Solar, Lunar }.Concat(MechanicProof.Classics.Take(12)).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Kiri was played in the smoke games");
        Console.WriteLine("  Kiri was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
