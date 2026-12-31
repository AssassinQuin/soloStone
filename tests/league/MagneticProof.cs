// 满场合并只能选机械所在的物理格，出牌不再占用一个随从格。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class MagneticProof
{
    internal static void Spark(string id, GameTag keyword)
    {
        if (keyword == GameTag.LIFESTEAL)
        {
            foreach (int slots in new[] { 2, 7 })
            {
                var probe = MechanicProof.NewGame();
                var player = probe.Player1;
                LeagueCardsProof.Summon(player, "SC_412");
                LeagueCardsProof.Summon(player, "TSC_928");
                for (int i = 2; i < slots; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
                probe.DeathProcessingAndAuraUpdate();
                MechanicProof.SetHand(player, id);
                MechanicProof.Mana(player, 1);
                var mech = player.BoardZone[1];
                int atk = mech.AttackDamage, hp = mech.Health;
                MechanicProof.Check(Generic.PlayCard(player, MechanicProof.InHand(player, id), zonePosition: 1)
                    && mech.AttackDamage == atk + 2 && mech.Health == hp + 1 && player.BoardZone.SlotCount == slots,
                    "the part gets the attack aura once without a separate Mech summon");
            }
        }
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        MechanicProof.SetHand(owner, id, MechanicProof.Ogre);
        MechanicProof.Mana(owner, 10);
        for (int i = 0; i < 7; i++)
            LeagueCardsProof.Summon(owner, i is 2 or 6 ? "GVG_044" : MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        var source = MechanicProof.InHand(owner, id);
        var offers = owner.Options().OfType<PlayCardTask>().Where(t => t.Source == source).ToList();
        MechanicProof.Check(source.IsPlayableByPlayer && offers.Select(t => t.ZonePosition).SequenceEqual(new[] { 2, 6 }),
            id + " offers only the two full-board magnetic placements");
        MechanicProof.Check(!Generic.PlayCard(owner, source, zonePosition: 0, skipPrePhase: true)
            && !Generic.PlayCard(owner, source, zonePosition: 7) && owner.RemainingMana == 10 && source.Zone == owner.HandZone,
            "illegal placements cannot spend mana or move the card");
        var host = owner.BoardZone[6];
        int attack = host.AttackDamage, health = host.Health;
        MechanicProof.Check(!BonusEffects.Active(host, keyword), "the host starts without the keyword");
        game.Process(offers.Last());
        MechanicProof.Check(owner.BoardZone.SlotCount == 7 && owner.BoardZone[6] == host
            && host.AttackDamage == attack + 1 && host.Health == health + 1 && BonusEffects.Active(host, keyword)
            && source.Zone == owner.SetasideZone && owner.RemainingMana == 9, id + " transfers stats and keyword once");
        MechanicProof.Check(!owner.Options().OfType<PlayCardTask>().Any(t => t.Source.Card.Id == MechanicProof.Ogre),
            "an ordinary minion still requires an empty slot");
    }
}
