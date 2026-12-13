using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 元素使者布鲁坎（AV_258，引擎文件 Sets/League/AV_258.cs）：8 费 30 血 5 甲的萨满传说英雄牌，「战吼：唤起两种元素之力。」
// 战吼是两步选择：第一步四个祈咒里选一个当场生效，第二步在剩下三个里选一个当场生效，然后技能换成没选的
// 两个之一（随机，读法）；四个祈咒和两个总技能每回合切换（引擎在回合结束换，读法）。一张牌一组断言：卡表数值、
// 战吼两步选择、每一步的效果、技能的切换、四张法术衍生牌和土灵守护者、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BrukanOfTheElementsProof
{
    private const string Id = "AV_258";
    private const string Earth = "AV_258pt", Water = "AV_258p2", Fire = "AV_258pt3", Lightning = "AV_258pt4";
    private static readonly string[] Invocations = { Earth, Water, Fire, Lightning };
    private const string Command = "AV_258pt7", Mastery = "AV_258p";
    private const string EarthSpell = "AV_258t", WaterSpell = "AV_258t2", FireSpell = "AV_258t3", LightningSpell = "AV_258t4";
    private static readonly string[] Spells = { EarthSpell, WaterSpell, FireSpell, LightningSpell };
    private const string Elemental = "AV_258t6";

    [GroupProof("card-AV_258")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Command, Mastery);
        MechanicProof.Registered(Invocations);
        MechanicProof.Registered(Spells);
        MechanicProof.Registered(Elemental);
        Numbers();
        TheBattlecryChoosesEarthAndFire();
        TheBattlecryChoosesWaterAndLightning();
        ThePowerSwapsEveryTurnOfMine();
        CommandLeftInPlace();
        EarthSpellSummons();
        WaterSpellHeals();
        FireSpellBurns();
        LightningSpellSweeps();
        EarthSpellFitsTheBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.HERO && card.Cost == 8 && card[GameTag.HEALTH] == 30 && card[GameTag.ARMOR] == 5
            && card.Class == CardClass.SHAMAN && card.Rarity == Rarity.LEGENDARY && card[GameTag.BATTLECRY] == 1,
            $"Bru'kan is an 8 mana Shaman legend hero card with 30 Health and 5 Armor: {card.Cost} mana, {card[GameTag.HEALTH]}, {card[GameTag.ARMOR]}");
        Check(Cards.GetHeroPower(card[GameTag.HERO_POWER]).Id == Command, "his Hero Power tag names Command the Elements");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Call upon the power of two Elements!"), $"his text: {text}");

        var command = Cards.FromId(Command);
        var mastery = Cards.FromId(Mastery);
        Check(command.Type == CardType.HERO_POWER && command.Cost == 2 && command.Power?.PowerTask == null,
            "Command the Elements is a 2 mana Hero Power with no effect of its own");
        Check(mastery.Type == CardType.HERO_POWER && mastery.Cost == 2 && mastery.Power?.PowerTask == null,
            "Elemental Mastery is a 2 mana Hero Power with no effect of its own");
        string shared = System.Text.RegularExpressions.Regex.Replace(command.Text, @"\s+", " ");
        Check(System.Text.RegularExpressions.Regex.Replace(mastery.Text, @"\s+", " ") == shared
            && shared.Contains("Call upon a different Element every turn!"),
            "Elemental Mastery carries the same text as Command: " + shared);

        foreach (string id in Invocations)
        {
            var power = Cards.FromId(id);
            string powerText = System.Text.RegularExpressions.Regex.Replace(power.Text, @"\s+", " ");
            Check(power.Type == CardType.HERO_POWER && power.Cost == 2 && powerText.Contains("Swaps each turn.")
                && power.Power?.PowerTask != null,
                id + " is a 2 mana Hero Power with an effect that swaps each turn");
        }
        foreach (string id in Spells)
        {
            var spell = Cards.FromId(id);
            Check(spell.Type == CardType.SPELL && spell.Cost == 0 && spell.Power?.PowerTask != null,
                id + " is a 0 mana spell with an effect");
        }
        var elemental = Cards.FromId(Elemental);
        Check(elemental.Type == CardType.MINION && elemental.Cost == 2 && elemental[GameTag.ATK] == 2
            && elemental[GameTag.HEALTH] == 3 && elemental.IsRace(Race.ELEMENTAL),
            $"Earthen Guardian is a 2 mana 2/3 Elemental: {elemental.Cost} mana, {elemental[GameTag.ATK]}/{elemental[GameTag.HEALTH]}");
    }

    // 战吼的第一步：四个祈咒里选一个。选大地祈咒：两个 2/3 嘲讽的土灵守护者当场落地；第二步在剩下三个里选，没有大地祈咒。
    // 选火焰祈咒：敌方英雄当场挨 6 点；然后战吼收尾，技能是没选的两个之一（流水、闪电）。
    private static void TheBattlecryChoosesEarthAndFire()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Card.Id == Id && player.Hero.Health == 30 && player.Hero.Armor == 5,
            $"Bru'kan is the hero: {player.Hero.Health} Health, {player.Hero.Armor} Armor");
        Check(player.Hero.HeroPower.Card.Id == Command, "the row's Command the Elements sits in the slot while the choice waits");
        Check(MechanicProof.PendingOptions(game, player) == 4, "the first step offers the four invocations");
        Check(Offers(game, player).Length == 4 && Offers(game, player).All(id => Invocations.Contains(id)),
            "the four offers are the four invocations: " + string.Join(", ", Offers(game, player)));

        MechanicProof.Answer(game, player, p => p.Card.Id == Earth);
        var elementals = player.BoardZone.Where(m => m.Card.Id == Elemental).ToArray();
        Check(elementals.Length == 2 && elementals.All(m => m.HasTaunt && m.AttackDamage == 2 && m.Health == 3),
            $"Earth Invocation resolved at once: two 2/3 Elementals with Taunt ({elementals.Length} came)");
        Check(MechanicProof.PendingOptions(game, player) == 3 && !Offers(game, player).Contains(Earth),
            "the second step offers three invocations and not the one already chosen: " + string.Join(", ", Offers(game, player)));

        MechanicProof.Answer(game, player, p => p.Card.Id == Fire);
        game.DeathProcessingAndAuraUpdate();
        Check(foe.Hero.Damage == 6, $"Fire Invocation resolved at once: the enemy hero took {foe.Hero.Damage}");
        Check(MechanicProof.PendingOptions(game, player) == 0 && !Generic.HasDecisionPlay(player), "the battlecry is finished");
        string power = player.Hero.HeroPower.Card.Id;
        Check(power == Water || power == Lightning, $"the slot holds one of the two unchosen invocations: {power}");
    }

    // 同一段战吼换两个祈咒：先流水（所有友方角色回 6），再闪电（敌方随从各挨 2）。
    private static void TheBattlecryChoosesWaterAndLightning()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var hurt = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        var victim = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        var survivor = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Damage(game, player.Hero, 5);
        MechanicProof.Damage(game, hurt, 1);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));

        MechanicProof.Answer(game, player, p => p.Card.Id == Water);
        Check(player.Hero.Damage == 0 && hurt.Health == hurt.Card[GameTag.HEALTH],
            $"Water Invocation resolved at once: the hero and the 3/2 are healed ({player.Hero.Damage} damage left, {hurt.Health}/{hurt.Card[GameTag.HEALTH]})");

        Check(MechanicProof.PendingOptions(game, player) == 3 && !Offers(game, player).Contains(Water),
            "the second step offers three invocations and not the one already chosen");
        MechanicProof.Answer(game, player, p => p.Card.Id == Lightning);
        game.DeathProcessingAndAuraUpdate();
        Check(victim.Zone.Type == Zone.GRAVEYARD && survivor.Health == survivor.Card[GameTag.HEALTH] - 2,
            $"Lightning resolved at once: the 3/2 died and the taunt is at {survivor.Health} of {survivor.Card[GameTag.HEALTH]}");
        string power = player.Hero.HeroPower.Card.Id;
        Check(power == Earth || power == Fire, $"the slot holds one of the two unchosen invocations: {power}");
    }

    // 换上来的祈咒带着「每回合切换」：我的回合结束换成另一个祈咒（不会还是同一个），对手的回合结束不动，
    // 下一个我的回合结束再换一次。
    private static void ThePowerSwapsEveryTurnOfMine()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        PlayAndChoose(player, Earth, Water);
        string first = player.Hero.HeroPower.Card.Id;
        Check(first == Fire || first == Lightning, $"after the battlecry the slot holds {first}, one of the two unchosen");

        MechanicProof.EndTurn(player);
        string second = player.Hero.HeroPower.Card.Id;
        Check(second != first && Invocations.Contains(second), $"my turn's end swapped the power: {first} -> {second}");
        MechanicProof.EndTurn(game.Player2);
        Check(player.Hero.HeroPower.Card.Id == second, "the opponent's turn end does not touch my power");
        MechanicProof.EndTurn(player);
        string third = player.Hero.HeroPower.Card.Id;
        Check(third != second && Invocations.Contains(third), $"my next turn's end swapped again, never the same twice: {second} -> {third}");
    }

    // 卡表指向的总技能留在技能位上过了一回合（英雄技能被禁的场合战吼不收尾），回合结束时它自己换出一个祈咒。
    private static void CommandLeftInPlace()
    {
        var player = MechanicProof.NewGame().Player1;
        MechanicProof.HeroPower(player, Command);
        Check(player.Hero.HeroPower.Card.Id == Command, "Command the Elements is in the slot");
        MechanicProof.EndTurn(player);
        Check(Invocations.Contains(player.Hero.HeroPower.Card.Id),
            $"left in place over a turn, Command is swapped for an invocation: {player.Hero.HeroPower.Card.Id}");
    }

    // 大地祈咒的法术（AV_258t）：0 费，召唤两个 2/3 嘲讽的土灵守护者。
    private static void EarthSpellSummons()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, EarthSpell);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, EarthSpell));
        Check(MechanicProof.Hand(player).Length == 0 && player.BoardZone.Count == 2
            && player.BoardZone.All(m => m.Card.Id == Elemental && m.HasTaunt && m.AttackDamage == 2 && m.Health == 3),
            $"the Earth spell summoned two 2/3 Elementals with Taunt: {player.BoardZone.Count} came");
    }

    // 流水祈咒的法术（AV_258t2）：0 费，所有友方角色回 6。
    private static void WaterSpellHeals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var hurt = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Damage(game, player.Hero, 5);
        MechanicProof.Damage(game, hurt, 1);
        MechanicProof.SetHand(player, WaterSpell);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, WaterSpell));
        Check(player.Hero.Damage == 0 && hurt.Health == hurt.Card[GameTag.HEALTH],
            $"the Water spell healed the hero and the 3/2 to full ({player.Hero.Damage} damage left, {hurt.Health}/{hurt.Card[GameTag.HEALTH]})");
    }

    // 火焰祈咒的法术（AV_258t3）：0 费，敌方英雄挨 6。
    private static void FireSpellBurns()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, FireSpell);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, FireSpell));
        Check(foe.Hero.Damage == 6, $"the Fire spell dealt 6 to the enemy hero: {foe.Hero.Damage}");
    }

    // 闪电祈咒的法术（AV_258t4）：0 费，敌方随从各挨 2。
    private static void LightningSpellSweeps()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var victim = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        var survivor = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, LightningSpell);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, LightningSpell));
        game.DeathProcessingAndAuraUpdate();
        Check(victim.Zone.Type == Zone.GRAVEYARD && survivor.Health == survivor.Card[GameTag.HEALTH] - 2
            && survivor.Zone.Type == Zone.PLAY && foe.Hero.Damage == 0,
            $"the Lightning spell killed the 3/2 and left the taunt at {survivor.Health} of {survivor.Card[GameTag.HEALTH]}; the hero is not hit");
    }

    // 召唤不停在满场上（引擎的 SummonTask 自己按空位停）：场上满 7 个时一张都不召唤也不崩，空 1 个位时只来一条。
    private static void EarthSpellFitsTheBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        for (int i = 0; i < 7; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, EarthSpell);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, EarthSpell));
        Check(player.BoardZone.Count == 7, $"a full board takes none of the two Elementals: {player.BoardZone.Count} stay");
        player.BoardZone[0].Destroy();
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, EarthSpell);
        MechanicProof.Play(player, MechanicProof.InHand(player, EarthSpell));
        var came = player.BoardZone.Count(m => m.Card.Id == Elemental);
        Check(player.BoardZone.Count == 7 && came == 1, $"one free slot takes exactly one Elemental: {came} came, {player.BoardZone.Count} stay");
    }

    // 冒烟：布鲁坎加十四张经典牌（正好 15 个 ID），贪心对镜子 8 局，局局打完；每次战吼答两次选择（策略随机选），
    // 技能位上的祈咒有人用过。
    private static void Smoke()
    {
        int chooses = 0, powers = 0;
        var used = new System.Collections.Generic.Dictionary<string, int>();
        var run = MechanicProof.Smoke("brukan", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) => {
            // 换牌的选项也是 CHOOSE：只数选旁区里的衍生牌的那一种（战吼的祈咒选择），选手上牌的是换牌。
            if (task is ChooseTask pick && pick.Choices.Count == 1
                && game.IdEntityDic[pick.Choices[0]].Zone.Type == Zone.SETASIDE) chooses++;
            if (task.PlayerTaskType != PlayerTaskType.HERO_POWER) return;
            var power = task.Source ?? task.Controller.Hero.HeroPower;
            used[power.Card.Id] = used.GetValueOrDefault(power.Card.Id) + 1;
            powers++;
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Bru'kan was played in the smoke games");
        Check(chooses == 2 * run.Played.GetValueOrDefault(Id),
            $"every Battlecry asked its two choices: {chooses} answers for {run.Played.GetValueOrDefault(Id)} plays");
        Check(powers > 0 && used.Keys.Any(id => Invocations.Contains(id)), "an invocation power was used in the smoke games");
        Console.WriteLine($"  Bru'kan was played {run.Played.GetValueOrDefault(Id)} times, {chooses} choices answered; "
            + "invocation powers used in the smoke games: "
            + string.Join(", ", used.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value)));
    }

    // 打出布鲁坎并按顺序选两个祈咒。
    private static void PlayAndChoose(Controller player, params string[] picks)
    {
        var game = player.Game;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string pick in picks) MechanicProof.Answer(game, player, p => p.Card.Id == pick);
        game.DeathProcessingAndAuraUpdate();
    }

    // 第一步、第二步各挂着的决定给出的牌 ID（写法同 MechanicProof.Answer 的查找）。
    private static string[] Offers(Game game, Controller player) =>
        game.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options)
            ?.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).ToArray() ?? Array.Empty<string>();

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
