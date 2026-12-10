using System;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.DRG
{
    // 巨龙降临（DRG）基础卡里没有行为的卡，一卡一文件，从这里登记（M3 第一批，2026-12-10）。
    internal static class DragonsCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(SkyRaider.DbfId, "DRG_024", SkyRaider.Configure);
            register(ParachuteBrigand.DbfId, "DRG_056", ParachuteBrigand.Configure);
            register(BadLuckAlbatross.DbfId, "DRG_071", BadLuckAlbatross.Configure);
            register(BadLuckAlbatross.TokenDbfId, "DRG_071t", BadLuckAlbatross.ConfigureToken);
            register(KoboldStickyfinger.DbfId, "DRG_082", KoboldStickyfinger.Configure);
            register(DarkSkies.DbfId, "DRG_204", DarkSkies.Configure);
        }
    }
}
