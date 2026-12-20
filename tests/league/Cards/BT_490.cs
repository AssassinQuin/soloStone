using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 吞噬魔法（BT_490，引擎文件 Sets/League/BT_490.cs）：1 费暗影法术（恶魔猎手），
// 「<b>沉默</b>一个敌方随从。<b>流放：</b>抽一张牌。」一组断言：卡表数值、卡面文本与流放标记、
// 沉默目标随从（嘲讽标签被摘、已受的伤保留）、手牌中间打出不抽牌、两端打出（流放成立）抽一张、
// 没有敌方随从时这张牌打不出去、不能指定我方随从、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ConsumeMagicProof
{
    private const string Id = "BT_490";

    [GroupProof("card-BT_490")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SilencesTheEnemyMinion();
        OutcastDrawsACard();
        MiddleOfTheHandDoesNotDraw();
        NeedsAnEnemyMinionTarget();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.COMMON && card[GameTag.SPELL_SCHOOL] == 6 && card[GameTag.OUTCAST] == 1,
            $"Consume Magic is a 1 mana Demon Hunter Shadow spell with Outcast: {card.Cost} mana, school {card[GameTag.SPELL_SCHOOL]}, outcast {card[GameTag.OUTCAST]}");
        Check(Text(card).Contains("Silence an enemy minion.") && Text(card).Contains("Outcast: Draw a card."),
            $"its text: {Text(card)}");
    }

    // 沉默：敌方嘲讽随从打出后标签被摘（TAUNT 退），已经受的 1 点伤保留；不流放就不抽牌。
    // 不流放的摆法是牌中间（左右各有牌）——两张手牌时这张牌自己就站在左端，流放是成立的（OutcastRules.AtEdge）。
    private static void SilencesTheEnemyMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        MechanicProof.Damage(game, taunt, 1);
        MechanicProof.SetHand(player, MechanicProof.Wisp, Id, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), taunt);
        game.DeathProcessingAndAuraUpdate();
        Check(taunt[GameTag.TAUNT] != 1, "the silenced Taunt carries no Taunt any more");
        Check(taunt.Damage == 1, "silence keeps the damage the minion already carried");
        Check(player.HandZone.Count == 2
            && player.HandZone.Any(c => c.Card.Id == MechanicProof.Wisp)
            && player.HandZone.Any(c => c.Card.Id == MechanicProof.Raptor),
            "without Outcast nothing is drawn: the hand keeps its two other cards");
    }

    // 流放：手里只有它一张（两端都成立）打出，沉默之后抽一张：手牌从 0 变 1，抽的是牌库的小精灵。
    private static void OutcastDrawsACard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        MechanicProof.SetHand(player, Id);
        int deck = player.DeckZone.Count;   // SetHand 把开局发到的手牌挪回了牌库底：基线要在换手之后数
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), taunt);
        game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.Count == 1 && player.DeckZone.Count == deck - 1,
            $"Outcast drew one card: hand {player.HandZone.Count}, deck {player.DeckZone.Count} (was {deck})");
        Check(player.HandZone.Single().Card.Id == MechanicProof.Wisp, "the drawn card is a deck Wisp");
    }

    // 手牌中间打出（左边和右边都有牌）：流放不成立，只沉默不抽。
    private static void MiddleOfTheHandDoesNotDraw()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        MechanicProof.SetHand(player, MechanicProof.Wisp, Id, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), taunt);
        game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.Count == 2, $"no draw from the middle of the hand: {player.HandZone.Count} cards left");
    }

    // 必须有敌方随从目标：敌方场上没随从时这张牌打不出去（对局照常）；我方随从也不是合法目标。
    private static void NeedsAnEnemyMinionTarget()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var mine = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        var spell = MechanicProof.InHand(player, Id);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, spell) == null
            && MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, spell).Length == 0,
            "with no enemy minion on the board the play is not offered at all");
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, spell, mine) == null,
            "my own minion is not a legal target: enemies only");
        MechanicProof.EndTurn(player);
        Check(game.Player1.HandZone.Any(c => c.Card.Id == Id), "the game went on with the spell still in hand");
    }

    // 冒烟：正常对局里沉默对面唯一随从，随后对局照常。
    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var theirs = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), theirs);
        Check(theirs[GameTag.TAUNT] != 1, "the smoke line: the enemy Taunt is silenced");
        MechanicProof.EndTurn(player);
        Check(game.Player1.BoardZone.IsEmpty, "the game went on after the silence");
    }

    private static string Text(Card card) => System.Text.RegularExpressions.Regex.Replace(
        card.Text.Replace("[x]", "").Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
