using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 海绵斧（MIS_101，引擎文件 Sets/League/MIS_101.cs）：5 费 5/1 死骑稀有武器（1 枚不洁符文），「每当你的
// 英雄攻击时，消耗3份残骸以获得+1耐久度。」
// 一张牌一组断言：卡表数值；开残骸的对局里攻击花 3 份残骸 +1 耐久、没残骸只磨损；1 点耐久、恰好 3 份时
// 先加耐久再扣攻击的那一次（斧头不碎）、0 份时打完就碎；残骸没开的对局花不掉（Gain 无效、TrySpend 失败）；
// 凯瑞甘（SC_004 多职业英雄牌）打出之后的英雄装斧照样养（负责人实机 game-2026_12_10_09_03_57-07 第
// 91/101/116 步的形状：英雄牌换了英雄，斧头靠每击 3 份残骸长期停在 1 耐久）；末尾冒烟（Runner 不开残骸，
// 对局照常打完）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class FoamrenderProof
{
    private const string Id = "MIS_101", Kerrigan = "SC_004";

    [GroupProof("card-MIS_101")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SpendsCorpsesForDurability();
        SustainsUnderTheKerriganHero();
        WithoutCorpsesTheAxeJustWears();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.DURABILITY] == 1
            && card.Class == CardClass.DEATHKNIGHT && card.Rarity == Rarity.RARE,
            $"Foamrender is a 5 mana 5/1 Death Knight rare weapon: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.DURABILITY]}, class {card.Class}");
    }

    // 和 LeagueDeathknightProof 一样：固定种子、不洗牌、狂野格式、联赛卡，另开残骸（EnableCorpses）；
    // 一号玩家给死骑英雄。
    private static Game NewCorpseGame()
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true, EnableCorpses = true,
            Player1HeroCard = Cards.FromId("HERO_11"), Player1HeroClass = CardClass.DEATHKNIGHT,
            Player1Deck = MechanicProof.Deck("CS2_029"), Player2Deck = MechanicProof.Deck("CS2_029") });
        game.StartGame();
        return game;
    }

    private static void AttackFace(Game game, Controller p, Controller o)
    {
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == o.Hero.Id);
        Check(task != null, "the hero attack on the face is offered");
        Check(game.Process(task), "the hero attack on the face is accepted");
    }

    private static void NextOwnTurn(Controller p)
    {
        MechanicProof.EndTurn(p);
        MechanicProof.EndTurn(p.Opponent);
    }

    // 装斧后每次攻击的账目：触发先花 3 份残骸 +1 耐久，攻击结算再磨 1——3 份残骸正好养一次攻击，
    // 耐久回到 1、斧头不碎（第一击就钉死了「先加耐久再磨损」）；没残骸的那次攻击没有 +1 可拿，
    // 磨损直接把斧打碎。同一把斧四次攻击（成就口径）加碎的那一次。
    private static void SpendsCorpsesForDurability()
    {
        var game = NewCorpseGame();
        var p = game.Player1;
        var o = game.Player2;
        MechanicProof.SetHand(p, Id);
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.AttackDamage == 5 && weapon.Durability == 1,
            $"Foamrender is equipped at 5/1: {weapon?.AttackDamage}/{weapon?.Durability}");
        MechanicProof.Armor(o, 100);

        for (int attack = 1; attack <= 4; attack++)
        {
            CorpseRules.Gain(p, 3);
            AttackFace(game, p, o);
            Check(weapon.Durability == 1 && CorpseRules.Available(p) == 0 && p.Hero.Weapon == weapon,
                $"attack {attack} spent 3 Corpses for +1 Durability, the wear left it at 1: {weapon.Durability} left, "
                + $"{CorpseRules.Available(p)} corpses, axe {(p.Hero.Weapon == weapon ? "equipped" : "gone")}");
            if (attack < 4) NextOwnTurn(p);
        }

        NextOwnTurn(p);
        AttackFace(game, p, o);
        Check(p.Hero.Weapon == null,
            $"with no Corpses to spend the wear breaks the axe: {p.Hero.Weapon?.Card.Id ?? "none"}");
    }

    // 凯瑞甘（SC_004，多职业英雄牌）打出之后装斧：换英雄、职业保持死骑；英雄攻击的触发（TriggerSource.HERO）
    // 对换上来的英雄照发，每击花 3 份残骸把 1 耐久养回来——负责人实机那局（2026-12-10，重演库
    // game-2026_12_10_09_03_57-07 第 91/101/116 步）斧头就这样一直活着。残骸账目今天的引擎里只有
    // GameConfig.EnableCorpses 这一条开关，零售那局的账是凯瑞甘带来的（重演时开关没开，斧头断掉——
    // 引擎侧「卡文件声明残骸账随英雄来」的路子待办，见对局报告），这里先用开关把这张形状钉住。
    private static void SustainsUnderTheKerriganHero()
    {
        var game = NewCorpseGame();
        var p = game.Player1;
        var o = game.Player2;
        MechanicProof.SetHand(p, Id, Kerrigan);
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Kerrigan));
        game.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Card.Id == Kerrigan && p.HeroClass == CardClass.DEATHKNIGHT,
            $"Kerrigan is the hero and the multi-class hero keeps the Death Knight class: {p.Hero.Card.Id}, {p.HeroClass}");
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.AttackDamage == 5 && weapon.Durability == 1,
            $"Foamrender is equipped under Kerrigan at 5/1: {weapon?.AttackDamage}/{weapon?.Durability}");
        MechanicProof.Armor(o, 100);
        for (int attack = 1; attack <= 3; attack++)
        {
            CorpseRules.Gain(p, 3);
            AttackFace(game, p, o);
            Check(weapon.Durability == 1 && CorpseRules.Available(p) == 0 && p.Hero.Weapon == weapon,
                $"attack {attack} under Kerrigan spent 3 Corpses for +1 Durability, the wear left it at 1: {weapon.Durability} left, "
                + $"{CorpseRules.Available(p)} corpses");
            if (attack < 3) NextOwnTurn(p);
        }
    }

    // 残骸没开的对局：Gain 记不上账、TrySpend 失败，攻击只磨损（打完就碎）。
    private static void WithoutCorpsesTheAxeJustWears()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck("CS2_029"), MechanicProof.Deck("CS2_029"));
        var p = game.Player1;
        var o = game.Player2;
        MechanicProof.SetHand(p, Id);
        MechanicProof.Mana(p, 10);
        MechanicProof.Play(p, MechanicProof.InHand(p, Id));
        var weapon = p.Hero.Weapon;
        Check(game.EnableCorpses == false, "this game has no corpse ledger");
        CorpseRules.Gain(p, 5);
        Check(CorpseRules.Available(p) == 0, $"corpses stay at 0 when the game has none enabled: {CorpseRules.Available(p)}");
        Check(!CorpseRules.TrySpend(p, 3), "spending Corpses fails without the ledger");
        MechanicProof.Armor(o, 100);
        AttackFace(game, p, o);
        Check(weapon.Durability == 0 && p.Hero.Weapon == null,
            "the axe only wears out and breaks: no gain without Corpses");
    }

    private static void Smoke()
    {
        // Runner 的冒烟局不开残骸：触发会点亮但花不掉，对局照常打完。
        var run = MechanicProof.Smoke("foamrender", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Foamrender was played in the smoke games");
        Console.WriteLine("  Foamrender was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
