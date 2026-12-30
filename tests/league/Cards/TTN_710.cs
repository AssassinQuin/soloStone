// 远古图腾（TTN_710，引擎文件 Sets/League/TTN_710.cs）的逐卡证明：卡表数值（0 费 0/3 图腾普通随从、
// 可收集、无战吼/亡语、卡面无文本）、打进场上就是 0/3 白板、挨 2 点不死、第 3 点死、过轮次不掉、末尾冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static class AncientTotemProof
{
    private const string Id = "TTN_710";

    [GroupProof("card-TTN_710")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        PlaysAsAVanillaTotem();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 0 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON,
            $"Ancient Totem is a 0 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} neutral common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card[GameTag.CARDRACE] == (int)Race.TOTEM && card.Collectible,
            "it is a collectible Totem");
        Check(card[GameTag.BATTLECRY] == 0 && card[GameTag.DEATHRATTLE] == 0 && card.Power == null,
            "it has no battlecry, no deathrattle and no power at all");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text == "", $"its text is empty as the card row says: \"{text}\"");
    }

    // 打出：场上 0/3 图腾白板，不触发任何东西；挨 2 点不倒（剩 1 血）、跨过一整轮还在、第 3 点倒下。
    private static void PlaysAsAVanillaTotem()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var totem = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(totem.AttackDamage == 0 && totem.Health == 3 && !totem.IsDormant,
            $"the totem is on the board as a 0/3: {totem.AttackDamage}/{totem.Health}");
        Check(foe.Hero.Health == 30 && player.BoardZone.Count == 1,
            "playing it triggers nothing on either side");

        MechanicProof.Damage(game, totem, 2);
        Check(totem.Health == 1 && totem.Zone == player.BoardZone,
            $"it survives 2 damage with 1 health left: {totem.Health}");

        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(totem.Zone == player.BoardZone && totem.Health == 1,
            "a full round passes and the totem stays");

        MechanicProof.Damage(game, totem, 1);
        Check(totem.Zone.Type == Zone.GRAVEYARD,
            "the third point of damage kills it");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("ancient-totem", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Ancient Totem was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
