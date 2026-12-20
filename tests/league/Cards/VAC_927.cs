using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 狂飙邪魔（VAC_927，引擎文件 Sets/League/VAC_927.cs）：2 费 2/2 恶魔/海盗（恶魔猎手），
// 「在一个友方海盗攻击后，使你的英雄在本回合中获得+1攻击力。」一组断言：卡表数值与卡面文本、
// 召唤出来的它确实是恶魔+海盗、友方海盗攻击后英雄 +1 攻击、它自己（也是海盗）攻击后同样加、
// 非海盗的攻击不加、多次攻击叠层、回合结束退干净（邪魔死了退也照做）、带武器时只加不碰武器那份、
// 冒烟。+1 的本回合附魔是本卡的 VAC_927e（行的指纹在 facts 里），与 AV_204e 同一家族同一条写法。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class AdrenalineFiendProof
{
    private const string Id = "VAC_927", Grant = "VAC_927e", Pirate = "CAP_105t", Axe = "CS2_106";

    [GroupProof("card-VAC_927")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Grant);   // Grant：本卡的一回合攻击附魔（VAC_927e），登记与行为一并核一次
        Numbers();
        PirateAttacksGiveTheHeroOneAttack();
        TheGainEndsWithTheTurnEvenWithTheFiendDead();
        WithAWeaponOnlyTheBonusIsUndone();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 2 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.COMMON,
            $"Adrenaline Fiend is a 2 mana 2/2 Demon Hunter minion: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(Text(card).Contains("After a friendly Pirate attacks, give your hero +1 Attack this turn."),
            $"its text: {Text(card)}");
        Check(Cards.FromId(Grant).Implemented, "the this-turn enchantment VAC_927e has a behaviour");
    }

    // 三个攻击者：邪魔自己（海盗）、我方猛禽（野兽，不加）、当回合召唤的突袭海盗 → 英雄 2 攻；回合结束退干净。
    private static void PirateAttacksGiveTheHeroOneAttack()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var fiend = LeagueCardsProof.Summon(player, Id);
        Check(fiend.IsRace(Race.DEMON) && fiend.IsRace(Race.PIRATE),
            $"the fiend is both Demon and Pirate: demon {fiend.IsRace(Race.DEMON)}, pirate {fiend.IsRace(Race.PIRATE)}");
        LeagueCardsProof.Summon(player, Pirate);
        LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        var prey1 = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        var prey2 = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        var prey3 = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Check(player.Hero.AttackDamage == 0, "the hero starts at 0 Attack");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, fiend, prey1)), "the fiend itself attacks (it is a Pirate)");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.AttackDamage == 1, $"after the pirate attack the hero has +1: {player.Hero.AttackDamage}");
        var beast = player.BoardZone.First(m => m.Card.Id == MechanicProof.Raptor);
        Check(game.Process(MinionAttackTask.Any(player, beast, prey2)), "my Raptor (no pirate) attacks");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.AttackDamage == 1, "the beast's attack adds nothing");
        var pirate2 = LeagueCardsProof.Summon(player, Pirate);             // Rush：召唤的当回合就能打
        Check(game.Process(MinionAttackTask.Any(player, pirate2, prey3)), "a second pirate attacks");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.AttackDamage == 2, $"each pirate attack stacks: {player.Hero.AttackDamage}");
        EndTurns(game, player, foe);
        Check(player.Hero.AttackDamage == 0, "the turn end strips the whole bonus");
    }

    // 邪魔死了，已给出的加成靠英雄身上的附魔照常退。
    private static void TheGainEndsWithTheTurnEvenWithTheFiendDead()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var fiend = LeagueCardsProof.Summon(player, Id);
        var pirate = LeagueCardsProof.Summon(player, Pirate);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, pirate, prey)), "the pirate attacks on my second turn");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.AttackDamage == 1, "the hero carries +1 Attack");
        MechanicProof.Damage(game, fiend, 2);                              // 邪魔死掉
        Check(fiend.Zone.Type == Zone.GRAVEYARD && player.Hero.AttackDamage == 1,
            "killing the fiend does not strip the grant already on the hero");
        EndTurns(game, player, foe);
        Check(player.Hero.AttackDamage == 0, "the turn end still strips the bonus without the fiend");
    }

    // 带武器：英雄 3 攻的斧子在身，加成叠到 4，回合结束只退加成那份（武器留在基础外，奥丁同一条规则）。
    private static void WithAWeaponOnlyTheBonusIsUndone()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, Id);
        var pirate = LeagueCardsProof.Summon(player, Pirate);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Axe);
        MechanicProof.Mana(player, 10);
        LeagueCardsProof.Play(game, Axe);
        Check(player.Hero.AttackDamage == 3, $"the axe alone gives 3: {player.Hero.AttackDamage}");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        var pirate2 = LeagueCardsProof.Summon(player, Pirate);
        var prey2 = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Check(game.Process(MinionAttackTask.Any(player, pirate2, prey2)), "the pirate attacks while the axe is out");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.AttackDamage == 4, $"weapon plus the bonus: {player.Hero.AttackDamage}");
        EndTurns(game, player, foe);
        Check(player.Hero.AttackDamage == 3, "the turn end strips the bonus and leaves the weapon's 3");
    }

    // 冒烟：邪魔在场、海盗动手、英雄当场多 1 攻。
    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, Id);
        var pirate = LeagueCardsProof.Summon(player, Pirate);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Check(player.Hero.AttackDamage == 0, "the smoke line starts at 0 Attack");
        Check(game.Process(MinionAttackTask.Any(player, pirate, prey)), "the pirate attacks in the smoke line");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.AttackDamage == 1, "the smoke line ends with the hero at 1 Attack");
    }

    private static void EndTurns(Game game, Controller player, Controller foe)
    {
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
    }

    private static string Text(Card card) => System.Text.RegularExpressions.Regex.Replace(
        card.Text.Replace("[x]", "").Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
