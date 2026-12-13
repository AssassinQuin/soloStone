using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 混调师（VAC_523，引擎文件 Sets/League/VAC_523.cs）：3 费 2/3 中立史诗随从，「战吼：制造一张法力值消耗为（1）的自定义药水牌。」，
// 衍生牌是大师特调（VAC_523t）。规则出处和读法在卡文件的注释里；制造的规则场景（成分池、第二步排除、效果先后、目标要求、
// 满手烧掉）在 PotionCraftProof。这里一张牌一组断言：卡表数值、战吼两步选择的性质（成分都是卡扎库斯 1 费那一路的、
// 第二步没有第一步选中的）、成品的数值和文本、两种成分各打一次的效果、满手、冒烟。
// 选中的成分是随机的：想要哪张成分就换牌重开，直到它被摆出来；选项都打印。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MixologistProof
{
    private const string Id = "VAC_523", Potion = "VAC_523t";
    private const string HeartOfFire = "CFM_621t2";    // 1 费成分：造成$3点伤害，要有目标
    private const string Kingsblood = "CFM_621t8";     // 1 费成分：抽一张牌
    private const string StonescaleOil = "CFM_621t3";  // 1 费成分：获得4点护甲值
    private const string Felbloom = "CFM_621t4";       // 1 费成分：对所有随从造成$2点伤害

    [GroupProof("card-VAC_523")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Potion);
        Numbers();
        TheIngredientsAreKazakusOneCostOnes();
        TheBattlecryOpensTheFirstPick();
        TheSecondPickExcludesTheFirst();
        TheCraftedPotion(Kingsblood, StonescaleOil, "Draw a card", "Gain 4 Armor", targeted: false);
        TheCraftedPotion(HeartOfFire, Felbloom, "$3 damage", "$2 damage to all minions", targeted: true);
        PlayingTheUntargetedPairDrawsAndArmors();
        PlayingTheTargetedPairDamagesTheHeroAndClearsTheBoard();
        AFullHandBurnsThePotion();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Proof.Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC && card[GameTag.BATTLECRY] == 1,
            $"Mixologist is a 3 mana 2/3 neutral epic minion with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, {card.Class}, {card.Rarity}");
        string text = Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Proof.Check(text.Contains("<b>Battlecry:</b> Craft a custom 1-Cost Potion."), $"his text: {text}");

        var potion = Cards.FromId(Potion);
        Proof.Check(potion.Type == CardType.SPELL && potion.Cost == 1 && !potion.Collectible,
            $"Mixologist's Special is a non-collectible 1-Cost spell: {potion.Cost}, collectible {potion.Collectible}");
        Proof.Check(potion.Text.Contains("{0}") && potion.Text.Contains("{1}"), $"its text is the two placeholders: {potion.Text.Replace("\n", " ")}");
    }

    // 成分是卡扎库斯的 1 费成分（引擎池 PotionCraftRules.Ingredients，全是 CFM_621t*）：性质断言 + 打印。
    private static void TheIngredientsAreKazakusOneCostOnes()
    {
        IReadOnlyList<Card> pool = PotionCraftRules.Ingredients;
        Console.WriteLine($"  the craft's ingredient pool ({pool.Count}): "
            + string.Join(", ", pool.Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal)));
        foreach (Card card in pool)
            Proof.Check(card.Id.StartsWith("CFM_621t", StringComparison.Ordinal) && card.Type == CardType.SPELL && card.Cost == 1,
                $"the pool card {card.Id} is one of Kazakus's 1-Cost ingredient spells");
    }

    // 战吼开出第一步：三个成分的选项。
    private static void TheBattlecryOpensTheFirstPick()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Proof.Check(MechanicProof.PendingOptions(game, player) == 3,
            $"the Battlecry offers three ingredients: {MechanicProof.PendingOptions(game, player)}");
        PrintOffers("first", player);
        var offers = Offers(player);
        foreach (Card offer in offers)
            Proof.Check(offer.Type == CardType.SPELL && offer.Cost == 1 && offer.Id.StartsWith("CFM_621t", StringComparison.Ordinal),
                $"the offered {offer.Id} is one of Kazakus's 1-Cost ingredient spells");
    }

    // 第二步的三个选项里没有第一步选中的成分；答完两次选择，手里是大师特调。
    private static void TheSecondPickExcludesTheFirst()
    {
        var (_, player, potion) = PotionCraftProof.CraftToTheEnd(PotionCraftProof.Pick.Any, PotionCraftProof.Pick.Any);
        Proof.Check(potion != null && potion.Card.Id == Potion, "answering both picks crafts Mixologist's Special into the hand");
    }

    // 成品的数值、文本、目标要求跟两个成分走。
    private static void TheCraftedPotion(string first, string second, string firstFragment, string secondFragment, bool targeted)
    {
        var (game, player, potion) = PotionCraftProof.CraftToTheEnd(PotionCraftProof.Pick.Id(first), PotionCraftProof.Pick.Id(second));
        Proof.Check(potion.Card.Id == Potion && potion.Card.Cost == 1,
            $"the crafted potion is the 1-Cost Mixologist's Special: {potion.Card.Id}, {potion.Card.Cost} mana");
        string text = Regex.Replace(potion.Card.Text, @"\s+", " ");
        Proof.Check(text.Contains(firstFragment), $"the potion's text carries the first ingredient: {text}");
        Proof.Check(text.Contains(secondFragment), $"the potion's text carries the second ingredient: {text}");
        var plays = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, potion);
        if (targeted)
            Proof.Check(plays.All(p => p.Target != null),
                $"the potion with Heart of Fire is only offered with a target: {plays.Length} plays");
        else
            Proof.Check(plays.Length == 1 && plays[0].Target == null,
                $"the potion without a targeted ingredient offers exactly one untargeted play: {plays.Length}");
    }

    // 皇血草+石鳞鱼油打出去：抽一张牌、4 点护甲值（两种成分各验一次的第一对）。
    private static void PlayingTheUntargetedPairDrawsAndArmors()
    {
        var (game, player, potion) = PotionCraftProof.CraftToTheEnd(PotionCraftProof.Pick.Id(Kingsblood), PotionCraftProof.Pick.Id(StonescaleOil));
        int hand = player.HandZone.Count;
        int armor = player.Hero.Armor;
        var play = MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, potion);
        Proof.Check(play != null && game.Process(play), "the untargeted potion play is accepted");
        // 药水离开了手牌，皇血草抽的那张顶上：手牌张数不变，药水不在手里。
        Proof.Check(player.HandZone.Count == hand && player.HandZone.All(c => c.Card.Id != Potion),
            $"Kingsblood's draw comes through the potion: hand {hand} -> {player.HandZone.Count}");
        Proof.Check(player.Hero.Armor == armor + 4, $"Stonescale Oil's Armor comes through the potion: {armor} -> {player.Hero.Armor}");
    }

    // 火焰之心+邪能花打出去：3 点伤害打在敌方英雄身上，邪能花的 2 点把对面的 1/1 扫掉（第二对）。
    private static void PlayingTheTargetedPairDamagesTheHeroAndClearsTheBoard()
    {
        var (game, player, potion) = PotionCraftProof.CraftToTheEnd(PotionCraftProof.Pick.Id(HeartOfFire), PotionCraftProof.Pick.Id(Felbloom));
        var foe = game.Player2;
        var enemyWisp = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        int heroHealth = foe.Hero.Health;
        var play = MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, potion, foe.Hero);
        Proof.Check(play != null, "the potion offers the enemy hero as a target");
        Proof.Check(game.Process(play), "the targeted potion play is accepted");
        Proof.Check(foe.Hero.Health == heroHealth - 3, $"Heart of Fire deals 3 to the enemy hero: {heroHealth} -> {foe.Hero.Health}");
        Proof.Check(enemyWisp.IsDead, "Felbloom's 2 damage kills the enemy 1/1 through the potion");
    }

    // 满手时制造出的药水烧掉（读法：Mixologist 页和 Kazakus 页都没有写满手的情况）。
    private static void AFullHandBurnsThePotion()
    {
        var (_, player, potion) = PotionCraftProof.CraftToTheEnd(PotionCraftProof.Pick.Any, PotionCraftProof.Pick.Any, fullHand: true);
        Proof.Check(potion == null, "with a full hand the potion is not in the hand");
        Proof.Check(player.GraveyardZone.Any(c => c.Card.Id == Potion), "the burnt potion is in the graveyard");
    }

    private static void Smoke()
    {
        // 贪心策略会把挂着的多步选择当成普通动作答掉，这里只读成「局打得完」。
        MechanicProof.Smoke("VAC_523", MechanicProof.Classics.Concat(new[] { Id }).ToArray());
    }

    private static List<Card> Offers(Controller player) =>
        player.Choice.Choices.Select(id => player.Game.IdEntityDic[id].Card).ToList();

    private static void PrintOffers(string step, Controller player) =>
        Console.WriteLine($"  {step} pick offers: {string.Join(", ", Offers(player).Select(o => o.Id))}");
}
