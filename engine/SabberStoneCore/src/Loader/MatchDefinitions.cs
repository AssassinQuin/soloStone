using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    /// <summary>
    /// 一局对局的规则该给一张牌用哪个定义。规则代码要拿“这张牌在这局里是什么”时只调这里，不要各自去拼：
    /// 经典对局换成经典版本（<see cref="ClassicMatchCatalog"/>），其余原样返回。狂野联赛不再有第二份定义
    /// （卡表是唯一数据源，2026-12-21 双版本退役）。写实体、换实体、加附魔、造光环这四处都用它，
    /// 漏掉一处就会有两种定义混在同一局里。
    /// </summary>
    internal static class MatchDefinitions
    {
        internal static Card Resolve(Game game, Card card) => ClassicMatchCatalog.Resolve(game, card);
    }
}
