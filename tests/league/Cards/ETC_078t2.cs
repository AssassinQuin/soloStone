// 黄金麦克风（ETC_078t2，引擎文件 Sets/League/ETC_078t2.cs）登记证明：facts 行数值（1 费武器）、
// 行为登记（白板，无 Power）。行为面（战吼装备）由本体 proof card-ETC_078 覆盖。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class GoldenMicrophoneProof
{
    private const string Id = "ETC_078t2";

    [GroupProof("card-ETC_078t2")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 1,
            $"the Golden Microphone is a 1 mana weapon: {card.Cost} mana, type {card.Type}");
        Check(card.Implemented && card.Power == null,
            "the golden microphone is implemented as a plain card: no Power (no card text)");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
