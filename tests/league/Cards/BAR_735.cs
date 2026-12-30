// 泽瑞拉（BAR_735，引擎文件 Sets/League/BAR_735.cs）的逐卡证明：卡表数值、卡面文本、本回合恢复过
// 生命值就对全部敌方随从造成等量伤害（只伤随从、英雄不掉血）、没恢复过不打、超量治疗不计、
// 上回合的恢复不计、多段恢复累加、末尾冒烟局。恢复走引擎共用的 HealingRules.Heal（LeaguePriest2Proof 同款）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static class XyrellaProof
{
    private const string Id = "BAR_735";

    [GroupProof("card-BAR_735")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DamageMatchesThisTurnsHeal();
        NoHealDealsNothing();
        OverhealDoesNotCount();
        HealsFromLastTurnDoNotCount();
        MultipleHealsAccumulate();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.LEGENDARY,
            $"Xyrella is a 4 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} priest legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: If you've restored Health this turn, deal that mu"), $"its text: {text}");
    }

    // 本回合恢复 6（英雄先挨 10 再被治疗 6），打出泽瑞拉：敌方两张 1/1 死、英雄不掉血（只伤随从）。
    private static void DamageMatchesThisTurnsHeal()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar1 = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        var boar2 = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        var healer = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Damage(game, player.Hero, 10);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        HealingRules.Heal((IPlayable)healer, new[] { (ICharacter)player.Hero }, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(boar1.Zone.Type == Zone.GRAVEYARD && boar2.Zone.Type == Zone.GRAVEYARD,
            "both enemy 1/1s died to the 6-damage sweep");
        Check(foe.Hero.Health == 30, $"only minions take the damage, the enemy hero keeps {foe.Hero.Health}");
    }

    // 本回合没恢复过：战吼空过。
    private static void NoHealDealsNothing()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(boar.Zone == foe.BoardZone && boar.Health == 1 && foe.Hero.Health == 30,
            $"with no healing this turn nothing happens: Boar at {boar.Health}, hero {foe.Hero.Health}");
    }

    // 超量治疗不计：治疗满血的己方 1/1（实际恢复 0），战吼不打。
    private static void OverhealDoesNotCount()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        var fullWisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        HealingRules.Heal((IPlayable)fullWisp, new[] { (ICharacter)fullWisp }, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(boar.Zone == foe.BoardZone && boar.Health == 1 && foe.Hero.Health == 30,
            $"an overheal restores nothing and arms nothing: Boar at {boar.Health}, hero {foe.Hero.Health}");
    }

    // 上回合的恢复不计：这回合再打就不带数。
    private static void HealsFromLastTurnDoNotCount()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        var healer = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Damage(game, player.Hero, 10);
        HealingRules.Heal((IPlayable)healer, new[] { (ICharacter)player.Hero }, 6);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(boar.Zone == foe.BoardZone && boar.Health == 1 && foe.Hero.Health == 30,
            $"last turn's heal is forgotten: Boar at {boar.Health}, hero {foe.Hero.Health}");
    }

    // 多段恢复累加：6 加 4 恢复了 10，打出泽瑞拉把敌方 6/7 的秃鹫人打穿（7 血装不下 10）。
    private static void MultipleHealsAccumulate()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var ogre = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        var healer = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Damage(game, player.Hero, 10);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        HealingRules.Heal((IPlayable)healer, new[] { (ICharacter)player.Hero }, 6);
        HealingRules.Heal((IPlayable)healer, new[] { (ICharacter)player.Hero }, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(ogre.Zone.Type == Zone.GRAVEYARD,
            $"6 + 4 restored = a 10-damage sweep killed the 7-health Ogre (zone {ogre.Zone.Type})");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("xyrella", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Xyrella was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
