using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 灌能战斧（REV_933，引擎文件 Sets/League/REV_933.cs）：3 费 2/3 武器。
// 「在你的英雄攻击后，使你受伤的随从获得+1/+2。注能（2）：改为+2/+2。」
// 按卡面文本钉住数值和两个版本的效果；注能本身的规则（怎么数、什么时候变）在 InfuseProof。
internal static class REV_933Proof
{
    private const string Id = "REV_933";
    private const string Infused = "REV_933t";

    [GroupProof("card-REV_933")]
    internal static void Run()
    {
        Card card = Cards.FromId(Id);
        Check(card.Implemented && Cards.FromId(Infused).Implemented, "the card and its Infused version have a behaviour");
        Check(EffectModules.LeagueVersions.Count(entry => entry.Id == Id) == 1 && EffectModules.LeagueVersions.Count(entry => entry.Id == Infused) == 1,
            "both versions are registered exactly once");
        Check(card.Cost == 3 && card.Type == CardType.WEAPON && card[GameTag.ATK] == 2 && card[GameTag.DURABILITY] == 3,
            $"3 mana 2/3 weapon: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.DURABILITY]}");
        Check(card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && card.HandProgress?.TargetId == Infused && card.HandProgress.Initial == 2,
            "Infused after 2 friendly deaths into REV_933t");
        HeroAttackBuffsDamaged(false, 4, 7, 7, 9);
        HeroAttackBuffsDamaged(true, 5, 7, 8, 9);
    }

    // 装上武器，旋风斩让自己的两个随从受伤，再召唤一个没受伤的，英雄攻击对面英雄：受伤的加，没受伤的不加。
    private static void HeroAttackBuffsDamaged(bool infused, int aAttack, int aHealth, int bAttack, int bHealth)
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Id);
        if (infused)
            for (int i = 0; i < 2; i++) Kill(game, LeagueCardsProof.Summon(player, "CS2_231"));
        string axe = infused ? Infused : Id;
        Check(player.HandZone.Single().Card.Id == axe, $"the axe in hand is {axe}: {player.HandZone.Single().Card.Id}");
        var a = LeagueCardsProof.Summon(player, "CS2_179");           // 3/5 嘲讽
        var b = LeagueCardsProof.Summon(player, "CS2_200");           // 6/7
        Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId("EX1_400")));
        LeagueCardsProof.Play(game, "EX1_400");                        // 旋风斩：所有随从受 1 点
        var c = LeagueCardsProof.Summon(player, "CS2_120");            // 2/3，没受伤
        Check(a.AttackDamage == 3 && a.Health == 4 && b.Health == 6, $"Whirlwind wounded both: {a.AttackDamage}/{a.Health}, {b.AttackDamage}/{b.Health}");
        LeagueCardsProof.Play(game, axe);
        Check(player.Hero.Weapon != null && player.Hero.AttackDamage == 2, $"the axe is equipped: attack {player.Hero.AttackDamage}");
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == game.Player2.Hero.Id);
        Check(task != null, "the hero can attack with the axe");
        Check(game.Process(task), "the hero attack is accepted");
        game.DeathProcessingAndAuraUpdate();
        string label = infused ? "Infused (+2/+2)" : "not Infused (+1/+2)";
        Check(a.AttackDamage == aAttack && a.BaseHealth == aHealth && b.AttackDamage == bAttack && b.BaseHealth == bHealth,
            $"{label}: after the hero attack the damaged minions are {a.AttackDamage}/{a.BaseHealth} and {b.AttackDamage}/{b.BaseHealth}, "
            + $"expected {aAttack}/{aHealth} and {bAttack}/{bHealth}");
        Check(c.AttackDamage == 2 && c.BaseHealth == 3, $"{label}: the undamaged minion is not buffed: {c.AttackDamage}/{c.BaseHealth}");
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
    private static Game NewGame() => LeagueCardsProof.NewGame(true, Enumerable.Repeat(Cards.FromId("CS2_231"), 20), Enumerable.Repeat(Cards.FromId("CS2_231"), 20));
    private static void Kill(Game game, Minion minion) { minion.Destroy(); game.DeathProcessingAndAuraUpdate(); }
}
