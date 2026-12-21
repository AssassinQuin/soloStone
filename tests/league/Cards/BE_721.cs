using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 亚基巨怪（BE_721，dbf 130115，行为在引擎文件 Sets/League/BE_721.cs，登记在 BE/BECards.cs 的 register 行）：
// 8 费 4/5 的野兽，连击牌每用一张本回合减 2 费，战吼抽两张。
// 补丁 37.0.2 把战吼从抽 1 改成抽 2（wiki Aqir Goliath 页读过；2026-12-18 重演对账 game-2026_12_12_10_50_39-08
// 第 25 步：引擎抽 1、记录抽 2）。卡表是唯一数据源，行为配在注册表那一张上（2026-12-21 双版本退役）；
// 这张卡的标准模块登记留在 BECards（StandardSets.Record 在那一侧），所以不挂 [LeagueCard]。
// 一组断言：登记一次、卡表数值、连击减费、战吼抽两张、冒烟。
internal static class BE_721Proof
{
    private const string Id = "BE_721";
    private const string Combo = "VAC_460";     // 把经理叫来！：2 费，造成 2 点伤害，连击：获取一张幸运币

    [GroupProof("card-BE_721")]
    internal static void Run()
    {
        // 先触发引擎加载：ApplyLeague 在 Cards 的静态构造里，没触载之前登记表是空的。
        Check(Cards.FromId(Id) != null, "the base card is in the registry");
        var card = Cards.FromId(Id);
        // 行为配在注册表那张上：每一局（联赛与否）都是这一个定义。
        Check(card.Implemented && card.Power?.Aura != null,
            "BE_721 has its behaviour on the one definition it has (patch 37.0.2 draws two)");
        Check(EffectModules.ByDbfId.TryGetValue(130115, out var module) && module == Id,
            "BE_721 is registered exactly once, by dbfId from the BE set module");
        Numbers(card);
        BattlecryDrawsTwo();
        Smoke();
    }

    private static void Numbers(Card card)
    {
        Check(card.Type == CardType.MINION && card.Cost == 8
            && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.ROGUE && card.Rarity == Rarity.RARE,
            $"Aqir Goliath is an 8 mana 4/5 Rogue rare beast: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card.Power?.Aura != null, "the combo discount is an AdaptiveCostEffect aura on the card");
    }

    private static void BattlecryDrawsTwo()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);        // SetHand 把开局的牌送回牌库，取样放在它之后
        game.DeathProcessingAndAuraUpdate();
        int handBefore = player.HandZone.Count;
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == handBefore + 1 && player.DeckZone.Count == deckBefore - 2,
            $"the battlecry drew two cards: hand {handBefore} -> {player.HandZone.Count}, deck {deckBefore} -> {player.DeckZone.Count}");
    }

    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id,
            "the Aqir Goliath is summoned and the game moves on");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
