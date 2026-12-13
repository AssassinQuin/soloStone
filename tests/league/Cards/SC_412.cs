using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 恶火、恶蝠和两个伺服器附魔（引擎文件 Sets/League/SC_412.cs）：数值、光环挂哪个附魔、变身目标；
// 发射时怎么变、变身后的数值在 StarshipProof 的场景里。
internal static class SC_412Proof
{
    private const string Id = "SC_412";

    [GroupProof("card-SC_412")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "SC_412t", "SC_412e1", "SC_412e2");
        var card = Cards.FromId(Id);
        Check(card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4 && card.Type == CardType.MINION
            && card.Class == CardClass.PALADIN && card.Rarity == Rarity.RARE && card[GameTag.CARDRACE] == 17,
            "Hellion is a 4 mana 4/4 paladin rare Mech");
        Check(card[GameTag.AURA] == 1 && !SabberStoneCore.Actions.StarshipRules.IsPiece(card),
            "it has an aura and is not a Starship Piece");
        var aura = card.Power?.Aura as Aura;
        Check(aura != null && aura.Type == AuraType.BOARD_EXCEPT_SOURCE
            && aura.EnchantmentCard?.Id == "SC_412e1"
            && card.Power.Trigger == null && card.Power.Enchant == null && card.Power.PowerTask == null,
            "its only Power is the board aura on the other friendly minions, carrying SC_412e1");
        Check(card.TransformAfterLaunch == "SC_412t", "it transforms into the Hellbat after a launch");

        // 恶蝠（SC_412t）：4 费 4/4，同款光环挂 SC_412e2，自己不再变身。
        var bat = Cards.FromId("SC_412t");
        Check(bat.Cost == 4 && bat[GameTag.ATK] == 4 && bat[GameTag.HEALTH] == 4 && bat.Type == CardType.MINION
            && bat.Class == CardClass.PALADIN && bat[GameTag.CARDRACE] == 17,
            "Hellbat is a 4 mana 4/4 paladin Mech");
        var batAura = bat.Power?.Aura as Aura;
        Check(batAura != null && batAura.Type == AuraType.BOARD_EXCEPT_SOURCE
            && batAura.EnchantmentCard?.Id == "SC_412e2",
            "the Hellbat's aura carries SC_412e2");
        Check(bat.TransformAfterLaunch == null, "the Hellbat does not transform again");

        // 智能伺服器（SC_412e1）：+1 攻击。
        var servos = Cards.FromId("SC_412e1");
        Check(servos.Type == CardType.ENCHANTMENT && servos.Power?.Enchant != null && servos.Power.Enchant.Effects.Length == 1,
            "Smart Servos is an enchantment of one effect (+1 Attack)");

        // 更智能的伺服器（SC_412e2）：+2 攻击和突袭（两个效果）。
        var smarter = Cards.FromId("SC_412e2");
        Check(smarter.Type == CardType.ENCHANTMENT && smarter.Power?.Enchant != null
            && smarter.Power.Enchant.Effects.Length == 2,
            "Smarter Servos is an enchantment of two effects (+2 Attack and Rush)");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
