// 伞降咒符（VAC_925，引擎文件 Sets/League/VAC_925.cs）：2 费邪能法术（恶魔猎手），
// 「在你的下个回合开始时，召唤两个1/1并具有冲锋的海盗。」一组断言：卡表数值与卡面文本、
// 构造代币（VAC_925t：卡表没有任何行，Configure 期经 Cards.DeclareRuntimeDefinition 登进注册表，
// dbf 0——FromId 解析得到、Power 白板非空）、打出的当回合不召唤、我方下个回合开始时两个
// 1/1 冲锋海盗落地、冲锋海盗当回合就能打英雄的脸、满场只召空位数、全满一个不召、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class SigilOfSkydivingProof
{
    private const string Id = "VAC_925", Token = "VAC_925t";

    [GroupProof("card-VAC_925")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SummonsTwoPiratesAtMyNextTurn();
        AChargePirateHitsTheFace();
        AFullBoardLimitsTheSummon();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 2 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.COMMON && card[GameTag.SPELL_SCHOOL] == 7,
            $"Sigil of Skydiving is a 2 mana Demon Hunter Fel spell: {card.Cost} mana, school {card[GameTag.SPELL_SCHOOL]}");
        Check(Text(card).Contains("At the start of your next turn, summon two 1/1 Pirates with Charge."),
            $"its text: {Text(card)}");
        // 代 token 走 DeclareRuntimeDefinition（dbf 0，卡表/HearthstoneJSON 都没有行）：FromId 解析得到
        // 注册进卡表的实例，Implemented 且挂着白板 Power。
        var token = Cards.FromId(Token);
        Check(token != null && token.AssetId == 0 && token.Implemented && token.Power != null,
            $"the Charge pirate token is registered via DeclareRuntimeDefinition (dbf 0, no row anywhere): " +
            $"FromId resolves it, implemented {token != null && token.Implemented}, power {(token != null && token.Power != null ? "present" : "missing")}");
    }

    // 打出的当回合不召唤；下个我方回合开始时两个 1/1 冲锋海盗落地。
    private static void SummonsTwoPiratesAtMyNextTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.IsEmpty, "the casting turn summons nothing yet");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        var pirates = player.BoardZone.Where(m => m.Card.Id == Token).ToArray();
        Check(pirates.Length == 2, $"my next turn start summoned two pirates: {pirates.Length}");
        Check(pirates.All(p => p.AttackDamage == 1 && p.Health == 1 && p.Card.Charge
            && p.IsRace(Race.PIRATE) && p.Controller == player),
            "each is a 1/1 Pirate with Charge fighting for the sigil's owner");
    }

    // 冲锋（不是近似里的突袭）：召唤的当回合就能打对方的英雄。
    private static void AChargePirateHitsTheFace()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        Check(foe.Hero.Damage == 0, "the enemy hero starts undamaged");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        var pirate = player.BoardZone.First(m => m.Card.Id == Token);
        Check(game.Process(MinionAttackTask.Any(player, pirate, foe.Hero)),
            "the Charge pirate can attack the enemy hero on the turn it arrives");
        game.DeathProcessingAndAuraUpdate();
        Check(foe.Hero.Damage == 1, $"the face took the pirate's 1 damage: {foe.Hero.Damage}");
    }

    // 满场时：六个空位一个 → 只召一个；七个全满 → 一个不召（引擎的召唤在满场时停下）。
    private static void AFullBoardLimitsTheSummon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Id == Token) == 1,
            $"with one slot free exactly one pirate fits: {player.BoardZone.Count} minions");

        game = MechanicProof.NewGame();
        player = game.Player1;
        foe = game.Player2;
        for (int i = 0; i < 7; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(player.BoardZone.Count == 7 && !player.BoardZone.Any(m => m.Card.Id == Token),
            "a completely full board summons none");
    }

    // 冒烟：咒符落地、海盗到场、冲锋海盗当场就动手，对局照常。
    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        var pirate = player.BoardZone.First(m => m.Card.Id == Token);
        Check(game.Process(SabberStoneCore.Tasks.PlayerTasks.MinionAttackTask.Any(player, pirate, prey)),
            "the smoke line: the fresh pirate can attack a minion right away");
        game.DeathProcessingAndAuraUpdate();
        Check(prey.Zone.Type == Zone.GRAVEYARD, "the game went on: the pirate killed the wisp");
    }

    private static string Text(Card card) => System.Text.RegularExpressions.Regex.Replace(
        card.Text.Replace("[x]", "").Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
