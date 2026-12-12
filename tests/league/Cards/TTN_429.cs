using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 阿曼苏尔和他的衍生（引擎文件 Sets/League/TTN_429.cs）：一张一张对数值和该有的行为；
// 「随从用了泰坦技能之后」和三个技能本身的场景在 TitanProof。附魔 TTN_429e 注册在上游的
// TitanographerOsk 文件里（同样的效果，召唤带 +2/+2 的复制就在用它），触须 YOG_514 的那条在 TTN_903 之外
// 的 YOG_516Proof 里对。
internal static class TTN_429Proof
{
    private const string Id = "TTN_429";

    [GroupProof("card-TTN_429")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "TTN_429t", "TTN_429t2", "TTN_429t3");
        var card = Cards.FromId(Id);
        Check(card.Cost == 7 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 10 && card.Type == CardType.MINION
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.LEGENDARY && card[GameTag.CARDRACE] == 0,
            "Aman'Thul is a 7 mana 3/10 priest legendary minion with no race");
        Check(card.TitanAbilities.SequenceEqual(new[] { "TTN_429t", "TTN_429t2", "TTN_429t3" }),
            "his three abilities in card order are Shape the Stars, Strike from History, Vision of Heroes");
        Check(card.Power?.Trigger != null && card.Power.Trigger.Type == TriggerType.AFTER_TITAN_ABILITY
            && card.Power.Trigger.TriggerSource == TriggerSource.SELF
            && card.Power.PowerTask == null && card.Power.Aura == null && card.Power.Enchant == null
            && card.Power.DeathrattleTask == null,
            "his only Power is the after-ability trigger on himself");

        // 三个技能牌：0 费牧师法术，各带一个任务，没有别的槽位。
        foreach (string ability in new[] { "TTN_429t", "TTN_429t2", "TTN_429t3" })
        {
            var spell = Cards.FromId(ability);
            Check(spell.Cost == 0 && spell.Type == CardType.SPELL && spell.Class == CardClass.PRIEST,
                ability + " is a 0-cost priest spell");
            Check(spell.Power?.PowerTask != null && spell.Power.Trigger == null && spell.Power.Aura == null
                && spell.Power.Enchant == null && spell.Power.DeathrattleTask == null,
                ability + " carries its task and nothing else");
        }
        // 扫出历史照卡面要两个敌方随从：要目标、要敌方随从，且少于两个敌方随从时不给用。
        var strike = Cards.FromId("TTN_429t2");
        Check(strike.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && strike.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && strike.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET)
            && strike.TargetingAvailabilityPredicate != null,
            "Strike from History requires an enemy minion target and is offered only with two enemy minions up");

        // 众神之父的威能（TTN_429e）：上游幕后写生人（TitanographerOsk）的文件里注册的 +2/+2 附魔，
        // 这里不登记第二遍（登记两遍同号会把整张卡表停掉）。
        var power = Cards.FromId("TTN_429e");
        Check(power.Type == CardType.ENCHANTMENT && power.Power?.Enchant != null,
            "Power of the Highfather is the upstream +2/+2 enchantment");
        Check(!EffectModules.LeagueVersions.Any(entry => entry.Id == "TTN_429e"),
            "Power of the Highfather needs no league registration of its own");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
