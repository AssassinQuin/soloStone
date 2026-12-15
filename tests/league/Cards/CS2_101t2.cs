using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 白银之手新兵（CS2_101t2，引擎文件 Sets/League/CS2_101t2.cs）：1 费 1/1 圣骑士白板衍生物。
// 它是 29.0（2024-03-11）「召唤白银之手新兵时七种画之一」的画变体 ID，不是新卡：引擎只有 CS2_101t 一行，
// 这里补定义行（tokens.txt）+ 白板登记，卡表数值断言 + 直接召唤一只；没有行为可写，不排冒烟局（白板衍生物没有可观察的行为）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CS2_101t2Proof
{
    private const string Id = "CS2_101t2";
    private const string Original = "CS2_101t";

    [GroupProof("card-CS2_101t2")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        Summonable();
    }

    private static void Numbers()
    {
        var variant = Cards.FromId(Id);
        Check(variant.Type == CardType.MINION && !variant.Collectible && variant.Cost == 1
            && variant[GameTag.ATK] == 1 && variant[GameTag.HEALTH] == 1 && variant.Class == CardClass.PALADIN
            && string.IsNullOrEmpty(variant.Text),
            $"Silver Hand Recruit (art variant) is an uncollectible vanilla 1 mana 1/1 Paladin: {variant.Cost} mana, {variant[GameTag.ATK]}/{variant[GameTag.HEALTH]}");
        var original = Cards.FromId(Original);
        Check(original.Cost == 1 && original[GameTag.ATK] == 1 && original[GameTag.HEALTH] == 1
            && original.Class == CardClass.PALADIN && !original.Collectible,
            $"it is the same recruit as {Original} (dbf 1652), one of the 7 art variants since patch 29.0: {original.Cost} mana, {original[GameTag.ATK]}/{original[GameTag.HEALTH]}");
    }

    private static void Summonable()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Minion recruit = LeagueCardsProof.Summon(player, Id);
        Check(recruit.Zone == player.BoardZone && recruit.AttackDamage == 1 && recruit.BaseHealth == 1,
            $"the art-variant recruit enters play as a 1/1: {recruit.AttackDamage}/{recruit.BaseHealth} in {recruit.Zone?.GetType().Name}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
