using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 剑圣奥卡尼（TSC_032，引擎文件 Sets/League/TSC_032.cs）：4 费 2/6 的中立传说随从，战吼秘密选择反制随从还是反制法术。
// 反制的规则场景在 CounterProof，这里一张牌一组断言：卡表数值、选择只开给主人、两种选择各拦什么、战吼触发两次。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BlademasterOkaniProof
{
    private const string Id = "TSC_032", MinionCounter = "TSC_032t", SpellCounter = "TSC_032t2";
    private const string Engineer = "EX1_015", Fireball = "CS2_029", Brann = "LOE_077";
    private const string Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor;

    [GroupProof("card-TSC_032")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, MinionCounter, SpellCounter);
        Numbers();
        TheChoiceIsOfferedToItsOwnerOnly();
        MinionCounterStopsAMinionAndNotASpell();
        SpellCounterStopsASpellAndNotAMinion();
        ADoubledBattlecryArmsBoth();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 6
            && card[GameTag.BATTLECRY] == 1 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY,
            $"Blademaster Okani is a 4 mana 2/6 neutral legend with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        foreach (var (id, name) in new[] { (MinionCounter, "Minion Counter"), (SpellCounter, "Spell Counter") })
        {
            var token = Cards.FromId(id);
            Check(token.Type == CardType.SPELL && token.Cost == 0 && token.Name.Contains(name),
                $"{name} is a 0 mana spell token: {token.Name}, {token.Cost} mana, {token.Type}");
        }
    }

    // 战吼开出两个选项（反制随从、反制法术），只开给主人：对手那边没有选择挂着；答完之前奥卡尼已经在战场上。
    private static void TheChoiceIsOfferedToItsOwnerOnly()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        var okani = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, okani);
        var offered = game.GetPendingDecisions().Where(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options)
            .SelectMany(d => d.Options).Select(o => ((IPlayable)game.IdEntityDic[o.EntityId]).Card.Id).OrderBy(x => x).ToArray();
        Check(offered.SequenceEqual(new[] { MinionCounter, SpellCounter }.OrderBy(x => x)),
            $"the Battlecry offers Minion Counter and Spell Counter: {string.Join(", ", offered)}");
        Check(MechanicProof.PendingOptions(game, foe) == 0, "the opponent is offered nothing: the choice is secret");
        Check(okani.Zone == player.BoardZone && Generic.HasDecisionPlay(player), "Okani is already on the board while his Battlecry waits for the answer");
        Check(player.RemainingMana == 6, "his 4 Mana Crystals were paid");
    }

    private static void MinionCounterStopsAMinionAndNotASpell()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var okani = PlayOkani(game, player, MinionCounter);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Fireball, Engineer);
        MechanicProof.Mana(foe, 10);
        int health = player.Hero.Health;
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Fireball), player.Hero);
        Check(player.Hero.Health == health - 6 && okani.Health == 6,
            $"the spell went through: the hero {health} to {player.Hero.Health}, Okani untouched at {okani.Health}");
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Engineer));
        Check(foe.BoardZone.Count == 0, "the minion was countered");
        Check(foe.RemainingMana == 10 - Cards.FromId(Fireball).Cost - Cards.FromId(Engineer).Cost,
            $"the Mana Crystals were spent: {foe.RemainingMana} left of 10 after {Cards.FromId(Fireball).Cost} and {Cards.FromId(Engineer).Cost}");
    }

    private static void SpellCounterStopsASpellAndNotAMinion()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var okani = PlayOkani(game, player, SpellCounter);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Engineer, Fireball);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Engineer));
        Check(foe.BoardZone.Count == 1, "the minion entered play");
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Fireball), okani);
        Check(okani.Health == 6 && okani.Damage == 0, $"the spell was countered: no damage on Okani (Health {okani.Health}, damage {okani.Damage})");
        Check(foe.RemainingMana == 10 - Cards.FromId(Engineer).Cost - Cards.FromId(Fireball).Cost,
            $"both Mana Crystals were spent: {foe.RemainingMana} left after {Cards.FromId(Engineer).Cost} and {Cards.FromId(Fireball).Cost}");
    }

    // 战吼触发两次（铜须）：第二次只给没选的那个；两种都挂着，各用掉一次。
    private static void ADoubledBattlecryArmsBoth()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        LeagueCardsProof.Summon(player, Brann);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        var okani = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, okani);
        Check(MechanicProof.PendingOptions(game, player) == 2, "the first run offers both options");
        MechanicProof.Answer(game, player, p => p.Card.Id == MinionCounter);
        Check(MechanicProof.PendingOptions(game, player) == 1 && Generic.HasDecisionPlay(player), "the second run offers one option");
        var other = MechanicProof.Answer(game, player);
        Check(other.Card.Id == SpellCounter && !Generic.HasDecisionPlay(player),
            $"the option left is Spell Counter: {other.Card.Id}");
        Check(CounterRules.Holds(okani, CardType.MINION) && CounterRules.Holds(okani, CardType.SPELL), "Okani holds both counters");
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Boar, Fireball, Raptor);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Boar));
        Check(foe.BoardZone.Count == 0 && CounterRules.Holds(okani, CardType.SPELL) && !CounterRules.Holds(okani, CardType.MINION),
            "a minion is countered and uses up the minion counter only");
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Fireball), okani);
        Check(okani.Damage == 0 && !CounterRules.Holds(okani, CardType.SPELL), "a spell is countered and uses up the spell counter");
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Raptor));
        Check(foe.BoardZone.Count == 1, "nothing is left: the next minion enters play");
    }

    private static void Smoke()
    {
        // 镜子里两边都有奥卡尼：打出的奥卡尼要么问一次（每次问都新造一张「反制随从」摆在选项里，数不同的选项实体），要么被对面
        // 的奥卡尼反制（打出去就躺在「移出对局」里，没有战吼）。两者加起来是打出的次数。
        Game current = null;
        var offered = new HashSet<long>();
        int asked = 0, countered = 0;
        var run = MechanicProof.Smoke("okani", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) => {
            if (!ReferenceEquals(game, current)) { current = game; offered.Clear(); }
            foreach (var d in game.GetPendingDecisions())
                if (d.Kind != DecisionKind.Options)
                    foreach (var o in d.Options)
                        if (((IPlayable)game.IdEntityDic[o.EntityId]).Card.Id == MinionCounter && offered.Add(o.EntityId)) asked++;
            if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == Id
                && task.Source[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME) countered++;
        });
        int played = run.Played.GetValueOrDefault(Id);
        Console.WriteLine($"  Okani was played {played} times in the smoke games: asked {asked}, countered by the other side's Okani {countered}");
        Check(played > 0 && asked > 0, "Blademaster Okani was played and asked in the smoke games");
        Check(asked + countered == played, $"each play either asked or was countered: asked {asked} + countered {countered} against {played} played");
        Check(countered > 0, "the mirror's Okanis countered each other in the smoke games");
    }

    // 在自己的回合从手里打出奥卡尼，选一种反制。
    private static Minion PlayOkani(Game game, Controller player, string choice)
    {
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        var okani = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, okani);
        MechanicProof.Answer(game, player, p => p.Card.Id == choice);
        Check(!Generic.HasDecisionPlay(player), "the Battlecry is finished after the answer");
        return okani;
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
