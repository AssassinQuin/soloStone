using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 「奥秘不会被揭示」（Actions/SecretRevealRules.cs，闸门在 Triggers/Trigger.Process 的派发处和 CounterRules.First 的
// 反制判定处）：场上有一张声明了它的随从（无语的证人 MAW_032）时，任何一方的奥秘都不激活、不翻开、留在秘密区；
// 随从离场恢复，同一个条件再满足就照常触发。规则场景正反两面都在这里；卡自己的数值和出牌在 Cards/MAW_032.cs。
// 上游的奥秘（EX1_609 狙击、EX1_294 镜像、MAW_006 异议）都是引擎里活着的行为，拿来当规则场景的道具。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SecretRevealProof
{
    private const string Id = "MAW_032";
    private const string Snipe = "EX1_609";        // 2 费猎人奥秘：对手打出随从后，对它造成 4 点伤害
    private const string Objection = "MAW_006";    // 3 费法师奥秘（反制）：反制对手打出的下一张随从牌
    private const string Boar = MechanicProof.Boar;     // 1 费 1/1
    private const string Raptor = MechanicProof.Raptor; // 2 费 3/2

    [GroupProof("secret-reveal")]
    internal static void Run()
    {
        BothSidesHeldAndRestored();
        ArrivesAtTheTriggerMoment();
    }

    // 双方的奥秘各一张（一号玩家的狙击、二号玩家的异议），证人在场都不激活、不翻开；证人死后同一个条件照常触发，
    // 各自翻开进墓地。反制型的秘密走的是 CounterRules 的判定，不是触发路径，也拦——闸门两处都问同一条规则。
    private static void BothSidesHeldAndRestored()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var witness = LeagueCardsProof.Summon(player, Id);
        Check(witness.Card.SecretsCantBeRevealed, "the witness on the board declares the effect");

        // 两张奥秘各在自己的一回合里挂上（proof 只在自己玩家的回合里武装一个玩家）。
        MechanicProof.SetHand(player, Snipe);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Snipe));
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Objection);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Objection));
        MechanicProof.EndTurn(foe);

        // 自己打出随从：异议（二号玩家的反制奥秘）不激活——随从照常进场。
        MechanicProof.SetHand(player, Raptor);
        MechanicProof.Mana(player, 10);
        var raptor = (Minion)MechanicProof.InHand(player, Raptor);
        MechanicProof.Play(player, raptor);
        Check(player.BoardZone.Contains(raptor) && raptor.Zone.Type == Zone.PLAY,
            "the minion was not countered and entered play");
        Check(foe.SecretZone.Count == 1 && foe.SecretZone.Single()[GameTag.REVEALED] == 0,
            "the foe's Secret is still armed, unrevealed");
        MechanicProof.EndTurn(player);

        // 对方打出随从：狙击（一号玩家的）不激活——随从满血进场、奥秘原地不动。
        MechanicProof.SetHand(foe, Boar);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Boar));
        Check(foe.BoardZone.Single(m => m.Card.Id == Boar).Health == 1,
            "the played minion entered play unharmed: Snipe's condition was met and stayed shut");
        Check(player.SecretZone.Count == 1 && player.SecretZone.Single()[GameTag.REVEALED] == 0,
            "the player's Secret is still armed, unrevealed");

        // 证人死后同一个条件触发：异议反制下一张随从牌，狙击对下一张打出的随从造成 4 点，各自翻开。
        MechanicProof.Damage(game, witness, 5);
        Check(witness.Zone.Type == Zone.GRAVEYARD, "the witness left the board");
        MechanicProof.EndTurn(foe);
        MechanicProof.SetHand(player, Raptor);
        MechanicProof.Mana(player, 10);
        var secondRaptor = (Minion)MechanicProof.InHand(player, Raptor);
        MechanicProof.Play(player, secondRaptor);
        Check(secondRaptor[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME,
            "the same condition fired once the witness was gone: Objection countered the minion");
        Check(foe.SecretZone.Count == 0 && foe.GraveyardZone.Any(c => c.Card.Id == Objection && c[GameTag.REVEALED] == 1),
            "the foe's Secret left the zone revealed");
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Boar);
        MechanicProof.Mana(foe, 10);
        var secondBoar = (Minion)MechanicProof.InHand(foe, Boar);
        MechanicProof.Play(foe, secondBoar);
        game.DeathProcessingAndAuraUpdate();
        Check(secondBoar.Zone.Type == Zone.GRAVEYARD, "the same condition fired once the witness was gone: Snipe killed the minion");
        Check(player.SecretZone.Count == 0 && player.GraveyardZone.Any(c => c.Card.Id == Snipe && c[GameTag.REVEALED] == 1),
            "the player's Secret left the zone revealed");
    }

    // 边角：证人在奥秘本该触发的那一刻才进场（它自己被打出的那一下，狙击就该对它打出 4 点）。
    // 判定点是激活那一刻（Triggers/Trigger.Process）：装填在打出序列的开头（战吼之前），证人那时还不在场上，
    // 派发时它在——拦。最自然的读法（记在汇报里）：在场就拦。
    private static void ArrivesAtTheTriggerMoment()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Snipe);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Snipe));
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Id, Boar);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Id));
        Check(foe.BoardZone.Single(m => m.Card.Id == Id).Health == 5,
            "the witness entered play unharmed: the secret's condition was met at its very entry and stayed shut");
        Check(player.SecretZone.Count == 1 && player.SecretZone.Single()[GameTag.REVEALED] == 0,
            "the Secret stayed armed and unrevealed");
        MechanicProof.EndTurn(foe);
        MechanicProof.Damage(game, foe.BoardZone.Single(m => m.Card.Id == Id), 5);
        MechanicProof.EndTurn(player);
        MechanicProof.Mana(foe, 10);
        var boar = (Minion)MechanicProof.InHand(foe, Boar);
        MechanicProof.Play(foe, boar);
        game.DeathProcessingAndAuraUpdate();
        Check(boar.Zone.Type == Zone.GRAVEYARD, "the same condition fired once the witness was gone: Snipe killed the minion");
        Check(player.SecretZone.Count == 0 && player.GraveyardZone.Any(c => c.Card.Id == Snipe && c[GameTag.REVEALED] == 1),
            "the Secret left the zone revealed");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
