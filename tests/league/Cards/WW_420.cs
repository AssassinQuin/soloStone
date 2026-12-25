using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 食人魔帮王牌（WW_420，引擎文件 Sets/League/WW_420.cs）的逐卡证明：卡表数值、卡面文本、
// FORGETFUL 在卡表（这卡不是打错敌人，是自己的 50/50）、攻击触发装上了；「每次攻击二选一」
// 按 24 个固定种子各开一局钉住——每局断言乱数恰好掷一次、圣盾和吸血恰得其一线不打折
// （圣盾吃下反击满血活着、吸血把打出去的 5 点给英雄回回来），跨局断言两个分支都出现过。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class OgreGangAceProof
{
    private const string Id = "WW_420";
    private const int Seeds = 24;

    [GroupProof("card-WW_420")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        EachAttackPicksExactlyOneBoon();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC,
            $"Ogre-Gang Ace is a 5 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} neutral epic: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card[GameTag.RUSH] == 1 && card[GameTag.FORGETFUL] == 1,
            "the table row carries Rush and the Forgetful keyword (the wiki's forgetful family: this card's 50/50 is the boon pick, not a redirect)");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Rush Whenever this attacks, gain Divine Shield. <i>(50% chance to gain Lifesteal instead.)</i>"), $"its text: {text}");
        Check(KingpinPud.GangDbfIds.Contains(101551),
            "the gang list of Kingpin Pud (WW_421) includes this Ace");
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

    // 自己英雄先挂 10 伤，对面摆嘲讽（CS2_179，3/5）。王牌 5 攻打嘲讽（打死）、被反击 3：
    // 圣盾分支=盾吃下反击，满血活着、英雄没回血；吸血分支=打出的 5 点给英雄回 5（10→5），自己剩 1。
    private static void EachAttackPicksExactlyOneBoon()
    {
        int shields = 0, lifesteals = 0;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var game = NewGame(seed);
            var (player, foe) = (game.Player1, game.Player2);
            var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
            player.Hero.Damage = 10;
            MechanicProof.Mana(player, 10);
            MechanicProof.SetHand(player, Id);
            MechanicProof.Play(player, MechanicProof.InHand(player, Id));
            var ace = player.BoardZone.Single(m => m.Card.Id == Id);
            Check(ace.ActivatedTrigger?.Type == SabberStoneCore.Enums.TriggerType.ATTACK,
                "the on-attack trigger is installed");
            var attack = MechanicProof.Find(player, PlayerTaskType.MINION_ATTACK, ace, taunt);
            Check(attack != null, "the attack on the taunt is offered");
            long before = game.Random.DrawCount;
            Check(game.Process(attack), "the attack is accepted");
            Check(game.Random.DrawCount - before == 1, $"seed {seed}: the trigger rolled exactly once");
            Check(taunt.Zone.Type == Zone.GRAVEYARD, "the 5 attack killed the taunt");

            bool shield = ace.Health == 4 && player.Hero.Damage == 10
                && ace[GameTag.DIVINE_SHIELD] == 0 && ace[GameTag.LIFESTEAL] == 0;
            bool drain = ace.Health == 1 && player.Hero.Damage == 5
                && ace[GameTag.LIFESTEAL] == 1 && ace[GameTag.DIVINE_SHIELD] == 0;
            Check(shield || drain, $"seed {seed}: exactly one boon was granted: ace {ace.Health}, "
                + $"hero damage {player.Hero.Damage}, ls {ace[GameTag.LIFESTEAL]}");
            if (shield) shields++; else lifesteals++;
        }
        Check(shields > 0 && lifesteals > 0,
            $"across {Seeds} seeds both paths occur: {shields} gained Divine Shield, {lifesteals} gained Lifesteal");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("ogre-gang-ace", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Ogre-Gang Ace was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
