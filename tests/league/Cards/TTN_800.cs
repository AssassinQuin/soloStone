using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 雷霆之神高戈奈斯和他的衍生（引擎文件 Sets/League/TTN_800.cs）：一张一张对数值和该有的行为；
// 减费光环和三个技能本身的场景在 TitanProof。
internal static class TTN_800Proof
{
    private const string Id = "TTN_800";

    [GroupProof("card-TTN_800")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "TTN_800t", "TTN_800t2", "TTN_800t3");
        var card = Cards.FromId(Id);
        Check(card.Cost == 6 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 7 && card.Type == CardType.MINION
            && card.Class == CardClass.SHAMAN && card.Rarity == Rarity.LEGENDARY && card[GameTag.CARDRACE] == 0,
            "Golganneth, the Thunderer is a 6 mana 5/7 shaman legendary minion with no race");
        Check(card.TitanAbilities.SequenceEqual(new[] { "TTN_800t", "TTN_800t2", "TTN_800t3" }),
            "his three abilities in card order are Roaring Oceans, Lord of Skies, Shargahn's Wrath");
        Check(card.Power?.Aura != null && card.Power.Trigger == null && card.Power.PowerTask == null
            && card.Power.Enchant == null && card.Power.DeathrattleTask == null,
            "his only Power is the hand cost aura");

        // 三个技能牌：0 费萨满法术，各带一个任务，没有别的槽位。
        foreach (string ability in new[] { "TTN_800t", "TTN_800t2", "TTN_800t3" })
        {
            var spell = Cards.FromId(ability);
            Check(spell.Cost == 0 && spell.Type == CardType.SPELL && spell.Class == CardClass.SHAMAN,
                ability + " is a 0-cost shaman spell");
            Check(spell.Power?.PowerTask != null && spell.Power.Trigger == null && spell.Power.Aura == null
                && spell.Power.Enchant == null && spell.Power.DeathrattleTask == null,
                ability + " carries its task and nothing else");
        }
        // 天空之王照卡面打「另一个随从」：要目标、要随从、不能选自己。
        var skies = Cards.FromId("TTN_800t2");
        Check(skies.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && skies.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && skies.PlayRequirements.ContainsKey(PlayReq.REQ_NONSELF_TARGET),
            "Lord of Skies requires a minion target that is not Golganneth himself");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
