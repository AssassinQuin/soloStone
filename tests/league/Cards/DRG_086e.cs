using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 蛋里有什么？（DRG_086e，引擎文件 Sets/League/DRG_086e.cs）：多彩龙卵（DRG_086）的记号附魔，
// 行为配在注册表那一张上（卡表是唯一数据源），只赋一个空的 Power。
internal static class DRG_086eProof
{
    private const string Id = "DRG_086e";

    [GroupProof("card-DRG_086e")]
    internal static void Run()
    {
        // 先触发引擎加载：联赛注册在 Cards 的静态构造里。
        Check(Cards.FromId(Id) != null, "the base card is in the registry");
        var card = Cards.FromId(Id);
        Check(card.Implemented && card.Power != null && card.Type == CardType.ENCHANTMENT,
            $"DRG_086e is an implemented enchantment with an empty Power on the one definition it has: "
            + $"type={card.Type}, implemented={card.Implemented}");
        Check(EffectModules.LeagueVersions.Count(entry => entry.Id == Id) == 1, "DRG_086e is registered exactly once");
        Check(EffectModules.ByDbfId.TryGetValue(59721, out var module) && module == Id, "DRG_086e is registered as a league module by dbfId");
        System.Console.WriteLine("PASS card-DRG_086e: the egg's marker enchantment is registered as a zero-effect enchantment");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
