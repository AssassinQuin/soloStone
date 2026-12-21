using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

// 生命的缚誓者艾欧娜尔和她的衍生（引擎文件 Sets/League/TTN_903.cs）：一张一张对数值和该有的行为；
// 「随从用了泰坦技能之后」和三个技能本身的场景在 TitanProof。
internal static class TTN_903Proof
{
    private const string Id = "TTN_903";

    [GroupProof("card-TTN_903")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "TTN_903t", "TTN_903t2", "TTN_903t3", "TTN_903t4");
        var card = Cards.FromId(Id);
        Check(card.Cost == 10 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 7 && card.Type == CardType.MINION
            && card.Class == CardClass.DRUID && card.Rarity == Rarity.LEGENDARY && card[GameTag.CARDRACE] == 0,
            "Eonar, the Life-Binder is a 10 mana 5/7 druid legendary minion with no race");
        Check(card.TitanAbilities.SequenceEqual(new[] { "TTN_903t", "TTN_903t2", "TTN_903t3" }),
            "her three abilities in card order are Spontaneous Growth, Bountiful Harvest, Flourish");
        Check(card.Power?.Trigger != null && card.Power.Trigger.Type == TriggerType.AFTER_TITAN_ABILITY
            && card.Power.Trigger.TriggerSource == TriggerSource.SELF
            && card.Power.PowerTask == null && card.Power.Aura == null && card.Power.Enchant == null
            && card.Power.DeathrattleTask == null,
            "her only Power is the after-ability trigger on herself");
        // 古树落在用了技能的泰坦右侧一格（SummonSide.RIGHT 锚在触发来源自己身上），不是场右端：
        // 重演 game-2026_12_11_08_46_21-07 第 38/50/53 步、game-2026_12_08_18_56_32-13 第 53 步，
        // 六次都是「泰坦位 +1」；wiki 的 Eonar 页没写落位，照记录。
        Check(card.Power.Trigger.SingleTask is SummonTask hook && hook.Card?.Id == "TTN_903t4"
            && hook.Side == SummonSide.RIGHT,
            "the after-ability hook summons the Timeless Ancient directly right of the titan");

        // 三个技能牌：0 费德鲁伊法术，各带一个任务，没有别的槽位。
        foreach (string ability in new[] { "TTN_903t", "TTN_903t2", "TTN_903t3" })
        {
            var spell = Cards.FromId(ability);
            Check(spell.Cost == 0 && spell.Type == CardType.SPELL && spell.Class == CardClass.DRUID,
                ability + " is a 0-cost druid spell");
            Check(spell.Power?.PowerTask != null && spell.Power.Trigger == null && spell.Power.Aura == null
                && spell.Power.Enchant == null && spell.Power.DeathrattleTask == null,
                ability + " carries its task and nothing else");
        }

        // 永恒古树（TTN_903t4）：5 费 5/5 德鲁伊随从，嘲讽（卡表标签），没有自己的行为。
        var ancient = Cards.FromId("TTN_903t4");
        Check(ancient.Cost == 5 && ancient[GameTag.ATK] == 5 && ancient[GameTag.HEALTH] == 5
            && ancient.Type == CardType.MINION && ancient.Class == CardClass.DRUID && ancient[GameTag.TAUNT] == 1,
            "the Timeless Ancient is a 5 mana 5/5 druid minion with Taunt");
        Check(ancient.Power == null, "the Timeless Ancient is a vanilla token");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
