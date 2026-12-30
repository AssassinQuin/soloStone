// 吸盘钩手（DED_511，引擎文件 Sets/League/DED_511.cs）的逐卡 proof：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class SuckerhookProof
{
    private const string Id = "DED_511";
    private const string Axe = "CS2_106";   // 炽炎战斧，3 费武器：+1 桶里必有真银圣剑（4 费）

    [GroupProof("card-DED_511")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        TransformsEquippedWeaponAtMyTurnEnd();
        NoWeaponLeavesTheTurnQuiet();
        StopsWhenItDies();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.SHAMAN && card.Rarity == Rarity.RARE,
            $"Suckerhook is a 4 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} shaman rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("At the end of your turn, transform your weapon into one that"), $"its text: {text}");
    }

    // 自己的回合结束换武器：炽炎战斧（3 费）变成 4 费的新武器（满耐久的新实体），旧斧进墓地。
    private static void TransformsEquippedWeaponAtMyTurnEnd()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var axe = Entity.FromCard(player, Cards.FromId(Axe)) as Weapon;
        player.Hero.AddWeapon(axe);
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.Summon(player, Id);
        Check(player.Hero.Weapon == axe && player.Hero.Weapon.Cost == 3, "the hero starts with the 3-cost Fiery War Axe");
        MechanicProof.EndTurn(player);
        var weapon = player.Hero.Weapon;
        Check(weapon != null && weapon != axe && weapon.Card.Cost == 4,
            $"my turn's end transformed the axe into a 4-cost weapon: {(weapon == null ? "none" : weapon.Card.Id + " " + weapon.Card.Cost + " mana")}");
        Check(weapon.Durability == weapon.Card[GameTag.DURABILITY],
            $"the new weapon is fresh: {weapon.Durability} of {weapon.Card[GameTag.DURABILITY]} durability");
        Check(player.GraveyardZone.Any(c => c.Card.Id == Axe), "the old axe went to the graveyard");
    }

    // 没武器就不响：空手的回合结束什么也不发生。
    private static void NoWeaponLeavesTheTurnQuiet()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Id);
        Check(player.Hero.Weapon == null, "the hero has no weapon");
        MechanicProof.EndTurn(player);
        Check(player.Hero.Weapon == null, "an empty weapon slot stays empty");
    }

    // 离场即停：吸盘钩手在回合结束前被结算掉，武器原样留着。
    private static void StopsWhenItDies()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var axe = Entity.FromCard(player, Cards.FromId(Axe)) as Weapon;
        player.Hero.AddWeapon(axe);
        LeagueCardsProof.Summon(player, Id).Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Count == 0, "Suckerhook died before the turn's end");
        MechanicProof.EndTurn(player);
        Check(player.Hero.Weapon == axe && player.Hero.Weapon.Cost == 3,
            $"the axe stayed after Suckerhook left play: {(player.Hero.Weapon == null ? "none" : player.Hero.Weapon.Card.Id)}");
    }

    // 冒烟：吸盘钩手加十四张经典牌（正好 15 个 ID），贪心对镜子 8 局，局局打完、钩手有打出。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("suckerhook", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Suckerhook was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
