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
            // DRG_056（空降歹徒）的行为在 Sets/League/ParachuteBrigand.cs、由 LeagueCards.cs 登记：
            // 同一个 dbfId 只能登记一次，这里再登记会在 Cards 的类型初始化器里把整张卡表炸掉
            //（2026-12-10 两处都登记过，全套 proof 当场起不来，见 docs/PITFALLS.md）。
            register(BadLuckAlbatross.DbfId, "DRG_071", BadLuckAlbatross.Configure);
            register(BadLuckAlbatross.TokenDbfId, "DRG_071t", BadLuckAlbatross.ConfigureToken);
            register(KoboldStickyfinger.DbfId, "DRG_082", KoboldStickyfinger.Configure);
            register(DarkSkies.DbfId, "DRG_204", DarkSkies.Configure);
        }
    }
}
