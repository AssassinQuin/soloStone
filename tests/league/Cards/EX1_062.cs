using SabberStoneCore.Model.Entities;

// 老瞎眼（EX1_062，dbf 736，行为留在 HofCardsGen 的光环）：4 费 2/4 中立传说鱼人，冲锋。
// 卡面「战场上每有一条其他鱼人便拥有 +1 攻击」——数双方战场的鱼人且不含自己；这组断言钉住四个方向。
internal static class EX1_062Proof
{
    private const string Id = "EX1_062";
    private const string Murloc = "CS2_168";    // 鱼人袭击者（CS2_168）：2/2 白板鱼人
    private const string NotMurloc = "CS2_231"; // 现役亡灵随从，非鱼人

    [GroupProof("card-EX1_062")]
    internal static void Run()
    {
        var game = MechanicProof.NewGame();
        var p1 = game.Player1;
        var p2 = game.Player2;
        var eye = LeagueCardsProof.Summon(p1, Id);
        Check(eye.AttackDamage == 2, $"alone on the board it stays 2 attack (self excluded): {eye.AttackDamage}");
        LeagueCardsProof.Summon(p1, Murloc);
        Check(eye.AttackDamage == 3, $"one friendly murloc gives +1: {eye.AttackDamage}");
        LeagueCardsProof.Summon(p1, NotMurloc);
        Check(eye.AttackDamage == 3, $"a non-murloc minion adds nothing: {eye.AttackDamage}");
        LeagueCardsProof.Summon(p2, Murloc);
        Check(eye.AttackDamage == 4, $"an enemy murloc counts too: {eye.AttackDamage}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
