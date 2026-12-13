using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 超级电容器和它的附魔（引擎文件 Sets/League/SC_405.cs）：数值、种族、星舰配件标记、战吼和发射共用一个任务；
// 星舰规则本身的场景在 StarshipProof。
internal static class SC_405Proof
{
    private const string Id = "SC_405";

    [GroupProof("card-SC_405")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "SC_405e");
        var card = Cards.FromId(Id);
        Check(card.Cost == 2 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 1 && card.Type == CardType.MINION
            && card.Class == CardClass.PALADIN && card.Rarity == Rarity.RARE && card[GameTag.CARDRACE] == 17,
            "Ultra-Capacitor is a 2 mana 1/1 paladin rare Mech");
        Check(card[GameTag.BATTLECRY] == 1 && StarshipRules.IsPiece(card),
            "it is a Starship Piece with a Battlecry");
        Check(card.Power?.PowerTask != null && card.Power.Trigger == null && card.Power.Aura == null
            && card.Power.Enchant == null && card.Power.DeathrattleTask == null,
            "its only Power is the Battlecry task");
        Check(ReferenceEquals(card.Power.PowerTask, card.StarshipLaunchTask),
            "the Battlecry task and the launch task are the same one");

        // 自我复制（SC_405e）：+1/+1 的附魔，一个任务两个效果，没有别的槽位。
        var enchant = Cards.FromId("SC_405e");
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Class == CardClass.PALADIN
            && enchant.Power?.Enchant != null && enchant.Power.Enchant.Effects.Length == 2,
            "Self Replicating is an enchantment of two effects (+1/+1)");
        Check(enchant.Power.Trigger == null && enchant.Power.Aura == null && enchant.Power.PowerTask == null,
            "the enchantment carries no task, trigger or aura");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
