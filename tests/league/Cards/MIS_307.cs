using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 水宝宝鱼人（MIS_307，引擎文件 Sets/League/MIS_307.cs）：1 费 1/1 鱼人；巨型版 MIS_307t1 8 费 8/8；
// 它的战吼召唤模塑鱼人宝宝（MIS_307t）。「巨型化。战吼：召唤一个具有突袭的鱼人宝宝，属性值等同于本随从的。」
// 巨型化本身的规则、场面快满的时候、属性值照抄，都在 MiniaturizeProof。
internal static class MIS_307Proof
{
    private const string Id = "MIS_307";
    private const string Gigantic = "MIS_307t1";
    private const string Tinyfin = "MIS_307t";

    [GroupProof("card-MIS_307")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Gigantic, Tinyfin);
        var growfin = Cards.FromId(Id);
        Check(growfin.Cost == 1 && growfin[GameTag.ATK] == 1 && growfin[GameTag.HEALTH] == 1 && growfin[GameTag.CARDRACE] == 14
            && growfin[GameTag.BATTLECRY] == 1 && growfin.OnPlayAdds?.SequenceEqual(new[] { Gigantic }) == true,
            $"1 mana 1/1 Murloc with a Battlecry that adds the Gigantic version: {growfin.Cost} mana, {growfin[GameTag.ATK]}/{growfin[GameTag.HEALTH]}, race {growfin[GameTag.CARDRACE]}");
        var gigantic = Cards.FromId(Gigantic);
        Check(gigantic.Cost == 8 && gigantic[GameTag.ATK] == 8 && gigantic[GameTag.HEALTH] == 8 && gigantic[GameTag.BATTLECRY] == 1 && gigantic.OnPlayAdds == null,
            $"the Gigantic version is 8 mana 8/8 with the same Battlecry and no Gigantify: {gigantic.Cost} mana, {gigantic[GameTag.ATK]}/{gigantic[GameTag.HEALTH]}");
        var tinyfin = Cards.FromId(Tinyfin);
        Check(tinyfin.Cost == 1 && tinyfin[GameTag.ATK] == 1 && tinyfin[GameTag.HEALTH] == 1 && tinyfin[GameTag.RUSH] == 1
            && tinyfin[GameTag.CARDRACE] == 14 && !tinyfin.Collectible && tinyfin[GameTag.BATTLECRY] == 0,
            $"Molded Tinyfin is an uncollectible 1 mana 1/1 Murloc with Rush: {tinyfin.Cost} mana, {tinyfin[GameTag.ATK]}/{tinyfin[GameTag.HEALTH]}, rush {tinyfin[GameTag.RUSH]}");
        Summon();
    }

    private static void Summon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var growfin = player.BoardZone.Single(m => m.Card.Id == Id);
        var tiny = player.BoardZone.Single(m => m.Card.Id == Tinyfin);
        Check(player.BoardZone.Count == 2 && tiny.ZonePosition == growfin.ZonePosition + 1 && tiny.AttackDamage == 1 && tiny.BaseHealth == 1
            && tiny[GameTag.RUSH] == 1,
            $"the Tinyfin is summoned to the right of Growfin as a 1/1 with Rush: {string.Join(",", player.BoardZone.Select(m => m.Card.Id + "@" + m.ZonePosition))}");
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Gigantic }), "the Gigantic version is in hand");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
