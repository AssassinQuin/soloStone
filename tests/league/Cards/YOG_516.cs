using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 脱困古神尤格-萨隆和他的衍生（引擎文件 Sets/League/YOG_516.cs）：一张一张对数值和该有的行为；
// 「随从用了泰坦技能之后」和三个技能本身的场景在 TitanProof。混乱触须 YOG_514 注册在上游的
// THE_LOST_CITY/ChaoticTendril.cs 里（连「施放随机法术、改良未来的触须」一起有行为），这里不登记第二遍。
internal static class YOG_516Proof
{
    private const string Id = "YOG_516";

    [GroupProof("card-YOG_516")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "YOG_516t", "YOG_516t2", "YOG_516t3");
        var card = Cards.FromId(Id);
        Check(card.Cost == 9 && card[GameTag.ATK] == 7 && card[GameTag.HEALTH] == 5 && card.Type == CardType.MINION
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.CARDRACE] == 0,
            "Yogg-Saron, Unleashed is a 9 mana 7/5 neutral legendary minion with no race");
        Check(card.TitanAbilities.SequenceEqual(new[] { "YOG_516t", "YOG_516t2", "YOG_516t3" }),
            "his three abilities in card order are Reign of Chaos, Induce Insanity, Tentacle Swarm");
        Check(card.Power?.Trigger != null && card.Power.Trigger.Type == TriggerType.AFTER_TITAN_ABILITY
            && card.Power.Trigger.TriggerSource == TriggerSource.SELF
            && card.Power.PowerTask == null && card.Power.Aura == null && card.Power.Enchant == null
            && card.Power.DeathrattleTask == null,
            "his only Power is the after-ability trigger on himself");

        // 三个技能牌：0 费中立法术，各带一个任务，没有别的槽位。
        foreach (string ability in new[] { "YOG_516t", "YOG_516t2", "YOG_516t3" })
        {
            var spell = Cards.FromId(ability);
            Check(spell.Cost == 0 && spell.Type == CardType.SPELL && spell.Class == CardClass.NEUTRAL,
                ability + " is a 0-cost neutral spell");
            Check(spell.Power?.PowerTask != null && spell.Power.Trigger == null && spell.Power.Aura == null
                && spell.Power.Enchant == null && spell.Power.DeathrattleTask == null,
                ability + " carries its task and nothing else");
        }
        // 混沌统治照卡面拿一个敌方随从：要目标、要敌方随从。
        var reign = Cards.FromId("YOG_516t");
        Check(reign.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && reign.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && reign.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET),
            "Reign of Chaos requires an enemy minion target");

        // 混乱触须（YOG_514）：1 费 1/1 中立随从，行为在上游的 ChaoticTendril 里（战吼施放随机法术并改良未来的触须），
        // 联赛侧不再登记（登记两遍同号会把整张卡表停掉）。
        var tendril = Cards.FromId("YOG_514");
        Check(tendril.Cost == 1 && tendril[GameTag.ATK] == 1 && tendril[GameTag.HEALTH] == 1
            && tendril.Type == CardType.MINION && tendril.Class == CardClass.NEUTRAL,
            "the Chaotic Tendril is a 1 mana 1/1 neutral minion");
        Check(tendril.Power?.PowerTask != null && tendril.Power.Trigger == null,
            "the Chaotic Tendril keeps its upstream battlecry");
        Check(!EffectModules.LeagueVersions.Any(entry => entry.Id == "YOG_514"),
            "the Chaotic Tendril needs no league registration of its own");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
