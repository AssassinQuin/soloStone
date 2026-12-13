using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 无语的证人（MAW_032，引擎文件 Sets/League/MAW_032.cs）：3 费 2/5 中立史诗随从（亡灵），「奥秘不会被揭示」。
// 它的规则效果本身在 Actions/SecretRevealRules.cs，规则场景在 SecretRevealProof；这里一张牌一组断言：卡表数值、
// 从手里打出后爆炸陷阱和冰冻陷阱的条件满足也不触发、不翻开，证人死后同一个条件照常触发并翻开、镜像（对面
// 的奥秘）一样被拦、沉默了的证人不算在场、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TightLippedWitnessProof
{
    private const string Id = "MAW_032";
    private const string Explosive = "EX1_610";   // 2 费猎人奥秘：己方英雄被攻击时对所有敌人造成 2 点伤害
    private const string Freezing = "EX1_611";    // 2 费猎人奥秘：敌方随从攻击时移回手牌，费用加（2）
    private const string Mirror = "EX1_294";      // 3 费法师奥秘：对手打出随从后召唤一个复制
    private const string Boar = MechanicProof.Boar;     // 1 费 1/1
    private const string Raptor = MechanicProof.Raptor; // 2 费 3/2
    private const string Silence = "EX1_332";     // 0 费牧师法术：沉默一个随从

    [GroupProof("card-MAW_032")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ExplosiveTrapHeldThenFires();
        ASilencedWitnessBlocksNothing();
        FreezingTrapHeldThenFires();
        BlocksTheFoesSecretsToo();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 5
            && card.IsRace(Race.UNDEAD) && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC
            && card[GameTag.COLLECTIBLE] == 1,
            $"Tight-Lipped Witness is a 3 mana 2/5 neutral Epic Undead: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, {card.Class}, {card.Rarity}");
        Check(card.SecretsCantBeRevealed, "the card declares that Secrets can't be revealed while it is on the board");
        Check(card.Text.Replace("\n", " ").Contains("can't be revealed"), $"its text: {card.Text.Replace("\n", " ")}");
    }

    // 打出证人、挂爆炸陷阱；对面随从攻击英雄，条件满足但陷阱不触发、不翻开，攻击照常结算；证人死后同一个攻击
    // 触发陷阱（翻开进墓地、攻击者死在伤害里、对面英雄吃 2 点）。
    private static void ExplosiveTrapHeldThenFires()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id, Explosive);
        MechanicProof.Mana(player, 10);
        var witness = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, witness);
        Check(player.BoardZone.Contains(witness) && witness.AttackDamage == 2 && witness.Health == 5
            && player.RemainingMana == 7, "the witness entered play at 2/5 for 3 Mana");
        MechanicProof.Play(player, MechanicProof.InHand(player, Explosive));
        Check(player.SecretZone.Count == 1, "the Explosive Trap is armed");
        MechanicProof.EndTurn(player);
        var attacker = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(foe);
        MechanicProof.EndTurn(player);
        Check(game.Process(MinionAttackTask.Any(foe, attacker, player.Hero)), "the enemy minion attacks the hero");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Damage == 1, $"the attack resolved as plain combat: {player.Hero.Damage} damage");
        Check(attacker.Zone.Type == Zone.PLAY, "the attacker survived");
        Check(player.SecretZone.Count == 1 && player.SecretZone.Single()[GameTag.REVEALED] == 0,
            "the trap met its condition while the witness was up and stayed shut");
        MechanicProof.Damage(game, witness, 5);
        Check(witness.Zone.Type == Zone.GRAVEYARD, "the witness left the board");
        MechanicProof.EndTurn(foe);
        MechanicProof.EndTurn(player);   // 一个随从一回合攻击一次：同一个条件在下一个攻击回合再验一次
        Check(game.Process(MinionAttackTask.Any(foe, attacker, player.Hero)), "the same attack is offered again");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Damage == 1, $"the attacker died in the trap's blast, so no combat damage was added: {player.Hero.Damage}");
        Check(attacker.Zone.Type == Zone.GRAVEYARD, "the attacker died to the trap");
        Check(foe.Hero.Damage == 2, $"the trap dealt its 2 damage to all enemies: {foe.Hero.Damage}");
        Check(player.SecretZone.Count == 0 && player.GraveyardZone.Any(c => c.Card.Id == Explosive && c[GameTag.REVEALED] == 1),
            "the trap left the secret zone revealed");
    }

    // 证人是光环（卡表的 AURA 标签）：沉默了就不算在场，同一个条件照常触发、翻开。
    private static void ASilencedWitnessBlocksNothing()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id, Explosive, Silence);
        MechanicProof.Mana(player, 10);
        var witness = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, witness);
        MechanicProof.Play(player, MechanicProof.InHand(player, Explosive));
        MechanicProof.Play(player, MechanicProof.InHand(player, Silence), witness);
        Check(witness.IsSilenced && witness.Zone.Type == Zone.PLAY, "the witness is silenced and still on the board");
        MechanicProof.EndTurn(player);
        var attacker = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(foe);
        MechanicProof.EndTurn(player);
        Check(game.Process(MinionAttackTask.Any(foe, attacker, player.Hero)), "the enemy minion attacks the hero");
        game.DeathProcessingAndAuraUpdate();
        Check(attacker.Zone.Type == Zone.GRAVEYARD && foe.Hero.Damage == 2,
            $"the trap fired under a silenced witness: the attacker is gone and the enemy hero took 2 ({foe.Hero.Damage})");
        Check(player.SecretZone.Count == 0 && player.GraveyardZone.Any(c => c.Card.Id == Explosive && c[GameTag.REVEALED] == 1),
            "the trap left the secret zone revealed under a silenced witness");
    }

    // 冰冻陷阱同理：证人在场不触发、不翻开（攻击照常结算），死后同一个攻击把攻击者退回手牌并加（2）费。
    private static void FreezingTrapHeldThenFires()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id, Freezing);
        MechanicProof.Mana(player, 10);
        var witness = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, witness);
        MechanicProof.Play(player, MechanicProof.InHand(player, Freezing));
        MechanicProof.EndTurn(player);
        var attacker = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(foe);
        MechanicProof.EndTurn(player);
        Check(game.Process(MinionAttackTask.Any(foe, attacker, player.Hero)), "the enemy minion attacks the hero");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Damage == 1, $"the attack resolved as plain combat: {player.Hero.Damage} damage");
        Check(attacker.Zone.Type == Zone.PLAY, "the attacker stayed on the board");
        Check(player.SecretZone.Count == 1 && player.SecretZone.Single()[GameTag.REVEALED] == 0,
            "the trap met its condition while the witness was up and stayed shut");
        MechanicProof.Damage(game, witness, 5);
        Check(witness.Zone.Type == Zone.GRAVEYARD, "the witness left the board");
        MechanicProof.EndTurn(foe);
        MechanicProof.EndTurn(player);   // 一个随从一回合攻击一次：同一个条件在下一个攻击回合再验一次
        MechanicProof.SetHand(foe);   // 清空对手的手牌（这回合开始又抽了一张），回手的精灵一眼可数
        Check(game.Process(MinionAttackTask.Any(foe, attacker, player.Hero)), "the same attack is offered again");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Damage == 1, $"the attack was cancelled: {player.Hero.Damage} damage");
        Check(foe.HandZone.Count == 1 && ReferenceEquals(foe.HandZone.Single(), attacker),
            $"the attacker was returned to its owner's hand: {string.Join(", ", MechanicProof.Hand(foe))}");
        Check(foe.HandZone.Single().Cost == 2, $"it costs (2) more in the hand: {foe.HandZone.Single().Cost}");
        Check(player.SecretZone.Count == 0 && player.GraveyardZone.Any(c => c.Card.Id == Freezing && c[GameTag.REVEALED] == 1),
            "the trap left the secret zone revealed");
    }

    // 卡面没有写「你的」：对面的奥秘一样被拦。镜像在证人死后同一个条件才召唤复制。
    private static void BlocksTheFoesSecretsToo()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id, Boar, Raptor);
        MechanicProof.Mana(player, 10);
        var witness = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, witness);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Mirror);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Mirror));
        MechanicProof.EndTurn(foe);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Boar));
        Check(foe.BoardZone.Count == 0, "no copy was summoned: the foe's Secret met its condition and stayed shut");
        Check(foe.SecretZone.Count == 1 && foe.SecretZone.Single()[GameTag.REVEALED] == 0,
            "the foe's Secret is unrevealed");
        MechanicProof.Damage(game, witness, 5);
        Check(witness.Zone.Type == Zone.GRAVEYARD, "the witness left the board");
        var raptor = (Minion)MechanicProof.InHand(player, Raptor);
        MechanicProof.Play(player, raptor);
        game.DeathProcessingAndAuraUpdate();
        var copy = foe.BoardZone.SingleOrDefault(m => m.Card.Id == Raptor && !ReferenceEquals(m, raptor));
        Check(copy != null && copy.AttackDamage == 3 && copy.Health == 2,
            "the same condition fired once the witness was gone: a copy of the played minion was summoned");
        Check(foe.SecretZone.Count == 0 && foe.GraveyardZone.Any(c => c.Card.Id == Mirror && c[GameTag.REVEALED] == 1),
            "the foe's Secret left the zone revealed");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("witness", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Tight-Lipped Witness was played in the smoke games");
        Console.WriteLine("  Tight-Lipped Witness was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
