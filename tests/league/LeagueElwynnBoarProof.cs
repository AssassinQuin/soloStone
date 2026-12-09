using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 埃尔文野猪（SW_075）和锯齿符文剑（SW_075t）的行为（T2 任务 6）。登记在 Sets/League/LeagueCards.cs。
// 口径（负责人 2026-12-09）：野猪的计数只算同一个玩家一方死掉的，对面死掉的不算；
// 计数从对局历史事实里读（不存计数器），所以 CloneForSimulation 带得走，两边也互不串。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueElwynnBoarProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-elwynn-boar")]
    internal static void Run()
    {
        ElwynnBoar();
        Sword();
        BoarClone();
        BoarOpponent();
        Console.WriteLine("PASS league elwynn boar: ten friendly deaths equip the 15/3 sword, one hero attack empties the"
            + " opponent's mana, the count survives a simulation clone and never crosses sides");
    }

    // 一次只杀一只野猪，好看清第 9 只之后的中间状态。杀法和引擎一样：标 ToBeDestroyed，走完整的死亡结算。
    private static void Die(Minion boar)
    {
        boar.ToBeDestroyed = true;
        boar.Game.DeathProcessingAndAuraUpdate();
    }

    // 第 1 到第 9 次死亡后没有武器；第 10 次后一号玩家装备 SW_075t，攻击 15、耐久 3。
    private static void ElwynnBoar()
    {
        var game = LeagueCardsProof.NewGame(true, "SW_075");
        for (int deaths = 1; deaths <= 10; deaths++)
        {
            Die(LeagueCardsProof.Summon(game, "SW_075"));
            var weapon = game.Player1.Hero.Weapon;
            if (deaths < 10)
                Check(weapon == null, $"no sword after {deaths} boar death(s)");
            else
            {
                Check(weapon != null && weapon.Card.Id == "SW_075t", "the tenth death equips the Sword of a Thousand Truths");
                Check(weapon.AttackDamage == 15 && weapon.Durability == 3, "the sword is a 15/3 weapon");
            }
        }
    }

    // 装备好的剑打一下对面英雄：对面 7 个法力水晶全没（BaseMana 0、RemainingMana 0）；不打就不动。
    private static void Sword()
    {
        var game = LeagueCardsProof.NewGame(true, "SW_075");
        Equip(game);
        game.Player2.BaseMana = 7;
        Check(game.Player2.BaseMana == 7 && game.Player2.RemainingMana == 7, "the opponent holds 7 mana crystals before the attack");
        AttackWithHero(game);
        Check(game.Player2.BaseMana == 0, "the hero attack destroys the opponent's mana crystals");
        Check(game.Player2.RemainingMana == 0, "the opponent keeps no mana");

        var idle = LeagueCardsProof.NewGame(true, "SW_075");
        Equip(idle);
        idle.Player2.BaseMana = 7;
        Check(idle.Player2.BaseMana == 7 && idle.Player2.RemainingMana == 7, "without an attack the opponent's mana is untouched");
    }

    // 装备走引擎自己的 WeaponTask（亡语装备用的就是它）：武器 Power 里的触发由它激活。
    private static void Equip(Game game)
    {
        new WeaponTask("SW_075t").Process(game, game.Player1, game.Player1.Hero, null, new TaskStack());
        Check(game.Player1.Hero.Weapon?.Card.Id == "SW_075t", "the sword is equipped through WeaponTask");
    }

    // 一号玩家的英雄（拿着武器）攻击对面的英雄，走真实的 HeroAttackTask。
    private static void AttackWithHero(Game game)
    {
        var attack = game.Player1.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK
            && t.Controller == game.Player1 && t.Target == game.Player2.Hero);
        Check(attack != null, "the armed hero attack is a legal option");
        Check(game.Process(attack), "the armed hero attack resolves");
    }

    // 9 只已死，克隆后再死一只：克隆里有武器，原对局没有（计数从历史事实读，跟着 Fork 走）。
    private static void BoarClone()
    {
        var game = LeagueCardsProof.NewGame(true, "SW_075");
        for (int deaths = 0; deaths < 9; deaths++)
            Die(LeagueCardsProof.Summon(game, "SW_075"));
        Check(game.Player1.Hero.Weapon == null, "nine deaths leave the original game without the sword");

        var clone = game.CloneForSimulation(1);
        Die(LeagueCardsProof.Summon(clone.Player1, "SW_075"));
        Check(clone.Player1.Hero.Weapon?.Card.Id == "SW_075t", "the clone's tenth death equips the sword in the clone");
        Check(game.Player1.Hero.Weapon == null, "the original game still has no sword");
    }

    // 对面死 10 只、自己一只没死：自己没有武器，对面的亡语看它自己的计数，武器归对面。
    private static void BoarOpponent()
    {
        var game = LeagueCardsProof.NewGame(true, "SW_075");
        for (int deaths = 0; deaths < 10; deaths++)
            Die(LeagueCardsProof.Summon(game.Player2, "SW_075"));
        Check(game.Player1.Hero.Weapon == null, "the opponent's ten deaths give me no sword");
        Check(game.Player2.Hero.Weapon?.Card.Id == "SW_075t", "the opponent's own count equips their sword");
    }
}
