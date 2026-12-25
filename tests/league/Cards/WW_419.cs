using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 食人魔帮骑手（WW_419，引擎文件 Sets/League/WW_419.cs）的逐卡证明：卡表数值、卡面文本、
// FORGETFUL 在卡表（这卡不是打错敌人，是自己的 50/50）、攻击触发装上了；「改为给英雄 +3 攻击」
// 的两个分支按 24 个固定种子各开一局钉住——每局断言乱数恰好掷一次（触发确实掷了）、恰中一个分支，
// 被打断的那次不消耗攻击次数；跨局断言两个分支都出现过；英雄的 +3 只到回合结束。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class OgreGangRiderProof
{
    private const string Id = "WW_419";
    private const int Seeds = 24;

    [GroupProof("card-WW_419")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        FiftyFiftyHeroAttackOrSwing();
        BuffLastsThisTurnOnly();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE,
            $"Ogre-Gang Rider is a 4 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} neutral rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card[GameTag.RUSH] == 1 && card[GameTag.FORGETFUL] == 1,
            "the table row carries Rush and the Forgetful keyword (the wiki's forgetful family: this card's 50/50 is the hero buff, not a redirect)");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Rush 50% chance to give your hero +3 Attack this turn instead of attacking."), $"its text: {text}");
        Check(KingpinPud.GangDbfIds.Contains(101550),
            "the gang list of Kingpin Pud (WW_421) includes this Rider");
    }

    // 固定种子、不洗牌、狂野联赛对局（LeagueCardsProof.NewGame 的形状，种子可换着跑）。
    private static Game NewGame(int seed)
    {
        var game = new Game(new GameConfig {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1Deck = MechanicProof.Deck(MechanicProof.Taunt), Player2Deck = MechanicProof.Deck(MechanicProof.Taunt) });
        game.StartGame();   // 不 Start 的 game 没有 STEP 标签，SetHand 的 OnHandEntry 直接炸（2026-12-25 批次②实测）
        return game;
    }

    // 对面摆嘲讽（CS2_179，3/5）：突袭只能打随从。50% 照常打（嘲讽掉 3、骑手挨 3），
    // 50% 攻击被取消、英雄拿 +3（嘲讽不掉血、骑手不掉血、攻击次数没花、还能再打）。
    private static void FiftyFiftyHeroAttackOrSwing()
    {
        int buffed = 0, swung = 0;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var game = NewGame(seed);
            var (player, foe) = (game.Player1, game.Player2);
            var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
            MechanicProof.Mana(player, 10);
            MechanicProof.SetHand(player, Id);
            MechanicProof.Play(player, MechanicProof.InHand(player, Id));
            var rider = player.BoardZone.Single(m => m.Card.Id == Id);
            Check(rider.ActivatedTrigger?.Type == SabberStoneCore.Enums.TriggerType.ATTACK,
                "the on-attack trigger is installed");
            var attack = MechanicProof.Find(player, PlayerTaskType.MINION_ATTACK, rider, taunt);
            Check(attack != null, "the attack on the taunt is offered");
            long before = game.Random.DrawCount;
            Check(game.Process(attack), "the attack is accepted");
            Check(game.Random.DrawCount - before == 1, $"seed {seed}: the trigger rolled exactly once");

            bool buff = player.Hero.AttackDamage == 3 && taunt.Health == 5 && rider.Health == 6
                && rider.NumAttacksThisTurn == 0;
            bool swing = player.Hero.AttackDamage == 0 && taunt.Health == 2 && rider.Health == 3
                && rider.NumAttacksThisTurn == 1;
            Check(buff || swing, $"seed {seed}: exactly one branch happened: hero atk {player.Hero.AttackDamage}, "
                + $"taunt {taunt.Health}, rider {rider.Health}, attacks {rider.NumAttacksThisTurn}");
            if (buff)
            {
                Check(rider.AttackableByRush, "the interrupted attack is not spent: the Rush minion can still attack");
                buffed++;
            }
            else swung++;
        }
        Check(buffed > 0 && swung > 0,
            $"across {Seeds} seeds both paths occur: {buffed} gave the hero +3, {swung} swung normally");
    }

    // +3 只到回合结束：给了的那一局过完一整轮，英雄回到 0 攻（回合结束清一回合效果）。
    private static void BuffLastsThisTurnOnly()
    {
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var game = NewGame(seed);
            var (player, foe) = (game.Player1, game.Player2);
            var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
            MechanicProof.Mana(player, 10);
            MechanicProof.SetHand(player, Id);
            MechanicProof.Play(player, MechanicProof.InHand(player, Id));
            var rider = player.BoardZone.Single(m => m.Card.Id == Id);
            var attack = MechanicProof.Find(player, PlayerTaskType.MINION_ATTACK, rider, taunt);
            Check(attack != null, "the attack on the taunt is offered");
            Check(game.Process(attack), "the attack is accepted");
            if (player.Hero.AttackDamage != 3) continue;          // 这一局掷到照常打，换下一局
            MechanicProof.EndTurn(player);
            MechanicProof.EndTurn(foe);
            Check(player.Hero.AttackDamage == 0, "the hero's +3 Attack is gone once the turn ended");
            return;
        }
        Check(false, $"no seed among {Seeds} rolled the hero buff; the cleanup was never exercised");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("ogre-gang-rider", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Ogre-Gang Rider was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
