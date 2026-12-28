// 活体利刃蕾茉妮雅（REV_316，引擎文件 Sets/League/REV_316.cs）：7 费 5/10 突袭的战士传说随从，
// 「在本随从攻击后，装备它。」；武器本体 REV_316t「在你的英雄攻击后，将这把剑移回战场。」
// 一组断言：卡表数值（随从和武器）、攻击后装备（攻血快照进武器）、直写的增益和已受伤害顺着
// 随从→武器→随从传下去、附魔增益（ULD_183e 的 +3/+3）也顺着走且回场时作为真实附魔重挂
// （沉默剥得掉）、战斗里被打死的不装备、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class RemorniaLivingBladeProof
{
    private const string Id = "REV_316", Weapon = "REV_316t", Carry = "REV_316e";
    private const string Bless = "ULD_183e";              // 阿努比萨斯之力：+3/+3 附魔（联赛登记过）

    [GroupProof("card-REV_316")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Weapon);
        Numbers();
        EquipsAfterAttackAndCarriesStats();
        AnEnchantedRemorniaCarriesTheBuff();
        DiesInCombatDoesNotEquip();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 7 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 10
            && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.LEGENDARY && card[GameTag.RUSH] == 1,
            $"Remornia is a 7 mana 5/10 Warrior legend with Rush: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, rush {card[GameTag.RUSH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Rush") && text.Contains("After this attacks, equip it."), $"her text: {text}");
        var weaponCard = Cards.FromId(Weapon);
        Check(weaponCard.Type == CardType.WEAPON && weaponCard.Cost == 7 && weaponCard[GameTag.ATK] == 5
            && weaponCard[GameTag.HEALTH] == 10,
            $"the weapon form is a 7 mana 5/10 weapon (Health is the durability slot): {weaponCard.Cost} mana, {weaponCard[GameTag.ATK]}/{weaponCard[GameTag.HEALTH]}");
        string weaponText = System.Text.RegularExpressions.Regex.Replace(weaponCard.Text, @"\s+", " ");
        Check(weaponText.Contains("After your hero attacks, return this to the battlefield."), $"its text: {weaponText}");
        // REV_316e 没有联赛行（无 fp，不挂 [LeagueCard]）：行为声明在卡表实例上，Power 与 Implemented 都在。
        var carry = Cards.FromId(Carry);
        Check(carry != null && carry.Power != null && carry.Implemented,
            "the stats enchantment REV_316e declares its behaviour on the card-table instance (Power and Implemented set)");
        Check(!SabberStoneCore.Loader.LeagueFacts.HasCardTableRow(Carry),
            "REV_316e still has no league row: it is not a registered league module");
        Check(Cards.FromId(Bless).Implemented, "the proof's +3/+3 enchantment ULD_183e is implemented");
    }

    // 攻击后装备：+3 攻的直写增益和先吃掉的 2 点伤害都跟着走（8/8 打小精灵，反击 1 点剩 7 血 → 武器 8/7）；
    // 英雄当回合就能拿它进攻（耐久 6，带 3 攻的迅猛龙反击英雄），武器把剑移回战场，
    // 召回的随从 8/6（武器当时的攻 / 剩余耐久）。
    private static void EquipsAfterAttackAndCarriesStats()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var body = player.BoardZone.Single(m => m.Card.Id == Id);
        body[GameTag.ATK] += 3;                       // 8 攻（直写）
        MechanicProof.Damage(game, body, 2);          // 剩 8 血
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Check(game.Process(MinionAttackTask.Any(player, body, prey)), "Rush lets her attack on the play turn");
        game.DeathProcessingAndAuraUpdate();
        Check(prey.Zone.Type == Zone.GRAVEYARD, "the wisp died to the 8 damage hit");
        Check(player.BoardZone.IsEmpty, "she left the board when she equipped");
        var weapon = player.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == Weapon && weapon.AttackDamage == 8 && weapon.Durability == 7,
            $"she equipped as a weapon carrying her stats (8 attack; 8 Health after the preset damage, the wisp's riposte cost one more): {weapon?.AttackDamage}/{weapon?.Durability}");

        var prey2 = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);   // 3/2
        Check(game.Process(HeroAttackTask.Any(player, prey2)), "the hero swings the blade at the raptor");
        game.DeathProcessingAndAuraUpdate();
        var returned = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(prey2.Zone.Type == Zone.GRAVEYARD, "the raptor died to the 8 damage hero hit");
        Check(player.Hero.Damage == 3, $"the raptor's riposte hit the hero: {player.Hero.Damage} damage");
        Check(player.Hero.Weapon == null, "the weapon is gone");
        Check(returned.AttackDamage == 8 && returned.Health == 6,
            $"she is back on the battlefield with the blade's attack and remaining durability (7 minus the hero's swing): {returned.AttackDamage}/{returned.Health}");
    }

    // 附魔增益跟着走：+3/+3 的附魔（阿努比萨斯之力）在身的 8/13 打小精灵（反击 1）剩 12 血 → 武器 8/12；
    // 英雄挥一次（耐久 11），移回战场时 8/11，且增量以真实附魔（REV_316e，行为声明在卡表实例上）重挂——
    // 沉默剥掉后回到本来的 5/10。
    private static void AnEnchantedRemorniaCarriesTheBuff()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var body = player.BoardZone.Single(m => m.Card.Id == Id);
        Generic.AddEnchantmentBlock(game, Cards.FromId(Bless), body, body);   // +3/+3
        Check(body.AttackDamage == 8 && body.Health == 13,
            $"the enchantment made her an 8/13: {body.AttackDamage}/{body.Health}");
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Check(game.Process(MinionAttackTask.Any(player, body, prey)), "the 8/13 attacks the wisp");
        game.DeathProcessingAndAuraUpdate();
        var weapon = player.Hero.Weapon;
        // 小精灵的反击先结算：8/13 挨 1 点 → 12 血进武器（同一口径：上一段 8/8 挨 1 → 8/7）。
        Check(weapon != null && weapon.AttackDamage == 8 && weapon.Durability == 12,
            $"the weapon carries the enchanted stats minus the riposte: {weapon?.AttackDamage}/{weapon?.Durability}");

        var prey2 = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        Check(game.Process(HeroAttackTask.Any(player, prey2)), "the hero swings the blade at the second wisp");
        game.DeathProcessingAndAuraUpdate();
        var returned = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(returned.AttackDamage == 8 && returned.Health == 11,
            $"she returns with the buff carried across the weapon trip (12 durability minus the hero's swing): {returned.AttackDamage}/{returned.Health}");
        Check(returned.AppliedEnchantments.Any(e => e.Card.Id == Carry),
            "the carried buff is a real enchantment entity again (REV_316e, declared on the card-table instance)");
        returned.Silence();
        Check(returned.AttackDamage == 5 && returned.Health == 10,
            $"silence strips the carried enchantment back to her printed stats: {returned.AttackDamage}/{returned.Health}");
    }

    // 战斗里被反击打死的不装备：先压到 1 血再撞 3 攻的迅猛龙，进墓地，手上没有武器。
    private static void DiesInCombatDoesNotEquip()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var body = player.BoardZone.Single(m => m.Card.Id == Id);
        MechanicProof.Damage(game, body, 9);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        Check(game.Process(MinionAttackTask.Any(player, body, prey)), "she attacks into the raptor at 1 Health");
        game.DeathProcessingAndAuraUpdate();
        Check(body.Zone.Type == Zone.GRAVEYARD, "the riposte killed her");
        Check(player.Hero.Weapon == null, "a minion that died in the attack does not equip: no weapon");
        Check(player.Hero.Damage == 0, "the riposte went into her, not the hero");
    }

    // 冒烟：她在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("remornia", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Remornia was played in the smoke games");
        Console.WriteLine($"  Remornia was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
