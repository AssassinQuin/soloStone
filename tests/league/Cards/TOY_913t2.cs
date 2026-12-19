using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 战斗邪犬（TOY_913t2，引擎文件 Sets/League/TOY_913t2.cs）：1 费 2/2 恶魔，初版印刷，
// 「After your hero attacks, gain +1 Attack.」（永久的成长）。
// 一张牌一组断言：卡表数值、英雄攻击一次本体 +1（2/2 → 3/2）、下一回合再攻击再 +1（→ 4/2）、
// 对面英雄的攻击不给本体涨、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_913t2Proof
{
    private const string Id = "TOY_913t2";

    [GroupProof("card-TOY_913t2")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        GrowsOnOwnHeroAttacks();
        OpponentsAttacksDoNotGrowIt();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 1 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.COMMON && !card.Collectible && card[GameTag.CARDRACE] == (int)Race.DEMON
            && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 2,
            $"Battlefiend is a 1 mana 2/2 Demon: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}");
    }

    // 每次自己的英雄攻击涨 1 点攻击，跨回合累计；一次攻击 +1，两次 +2（英雄攻击力照 proof 的摆法直接给属性）。
    private static void GrowsOnOwnHeroAttacks()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var fiend = LeagueCardsProof.Summon(player, Id);
        Check(fiend.AttackDamage == 2 && fiend.Health == 2, "the 2/2 is on the board");
        player.Hero.AttackDamage = 2;   // 摆攻击力：本来要走武器或英雄技能，这里直接给属性（同 Mana、Armor 的摆法）
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the hero attacks");
        Check(fiend.AttackDamage == 3 && fiend.Health == 2, $"one hero attack grew it to 3/2: {fiend.AttackDamage}/{fiend.Health}");
        Check(!player.Hero.CanAttack, "the hero has attacked once and is spent this turn");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        player.Hero.AttackDamage = 2;
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the hero attacks again next turn");
        Check(fiend.AttackDamage == 4 && fiend.Health == 2, $"the second hero attack grew it to 4/2: {fiend.AttackDamage}/{fiend.Health}");
        Check(foe.Hero.Health == 26, $"the two attacks dealt 2 to the enemy hero: {foe.Hero.Health} health");
    }

    // 对面的英雄攻击不算（触发只认自己人的英雄）。
    private static void OpponentsAttacksDoNotGrowIt()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var fiend = LeagueCardsProof.Summon(player, Id);
        Check(fiend.AttackDamage == 2, "the fresh fiend is 2 attack");
        MechanicProof.EndTurn(player);
        foe.Hero.AttackDamage = 1;
        Check(game.Process(HeroAttackTask.Any(foe, player.Hero)), "the enemy hero attacks");
        Check(fiend.AttackDamage == 2, $"the enemy hero's attack grew nothing: {fiend.AttackDamage} attack");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("battlefiend-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Battlefiend was played in the smoke games");
        Console.WriteLine("  Battlefiend was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
