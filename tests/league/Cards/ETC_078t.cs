// 破损的麦克风（ETC_078t，引擎文件 Sets/League/ETC_078t.cs）登记证明：facts 行数值（1 费武器）、
// 行为登记、Power 非空，快照闸——诅咒触发器（CustomTask 委托在 Power 图里）挂上后 SaveSnapshot
// 往返不炸（ContinuationRegistry 只键 Cards.All 实例 Power 图里的委托，TTN_842t1 运行时构造的实爆先例）。
// 行为面（装备与 +1 伤害、诅咒随武器离手失效）由本体 proof card-ETC_078 覆盖。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class BrokenMicrophoneProof
{
    private const string Id = "ETC_078t";
    private const string Blingtron = "ETC_078";

    [GroupProof("card-ETC_078t")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SnapshotKeepsWorking();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 1,
            $"the Broken Microphone is a 1 mana weapon: {card.Cost} mana, type {card.Type}");
        Check(card.Power != null && card.Power.Trigger != null,
            "the curse trigger is declared on the card-table instance");
    }

    // 快照闸：装备着破损麦克风的局（PREDAMAGE 触发器已激活）必须能存快照并回读。
    private static void SnapshotKeepsWorking()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Blingtron);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Blingtron));
        Check(foe.Hero.Weapon != null && foe.Hero.Weapon.Card.Id == Id,
            "the foe equips the broken microphone");
        byte[] bytes = game.SaveSnapshot();
        Game loaded = Game.LoadSnapshot(bytes);
        Check(loaded != null && loaded.Player2.Hero.Weapon != null && loaded.Player2.Hero.Weapon.Card.Id == Id,
            "a game with the cursed weapon survives a snapshot round-trip");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
