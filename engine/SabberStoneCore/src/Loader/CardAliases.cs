using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    /// <summary>
    /// 卡牌别名：硬币的各扩展印制版、皮肤英雄、皮肤技能。负责人 2026-12-18 定：它们在引擎里归一为正主
    /// 那一个卡牌。表由 tools/gen_league_facts.py 从卡表生成（facts/league/aliases.json，随程序集嵌入），
    /// 生成规则见该脚本的说明；功能变体不进表（JAIL_504t 三枚阵营硬币、变形/升级类皮肤技能）。
    /// 别名在注册表里没有自己的键（Bind 把上游给印制版建的卡从注册表删掉），FromId/FromAssetId
    /// 查不到时按表解析到正主那一个 Card 对象。正主缺失、别名遮住注册表已有的卡（生成规则不该放行的）、
    /// 别名重复或正主自己是别名，装载时抛错。引擎代码不写任何别名卡号，表就是数据。
    /// </summary>
    internal static class CardAliases
    {
        internal const string Meta = "league-aliases";
        private const string Resource = "SabberStoneCore.Resources.Facts.League.aliases.json";

        internal sealed class Entry
        {
            public string Id;
            public int Dbf;
            public string Canonical;        // 留档显示; canonicalDbf 给了就由引擎按 dbf 解析, 这个字符串不参与核对
            public int CanonicalDbf;        // > 0 时生效: 正主是持有这个 asset id 的那一张
        }

        internal sealed class Document
        {
            public string Meta;
            public Entry[] Aliases;
        }

        /// <summary>表里的全部别名，装载后只读。给 proof 和生成侧核对用。</summary>
        internal static Entry[] Entries { get; private set; }

        private static Dictionary<string, Card> _byId;
        private static Dictionary<int, Card> _byDbf;

        /// <summary>注册表装完（含联赛卡）之后调用一次：读表、核对、建解析索引，并从注册表删掉别名的键。</summary>
        internal static void Bind(IReadOnlyDictionary<string, Card> cards)
        {
            Document document;
            using (Stream stream = typeof(CardAliases).Assembly.GetManifestResourceStream(Resource))
                document = Read(stream);

            Entries = document.Aliases;
            _byId = new Dictionary<string, Card>(Entries.Length, StringComparer.Ordinal);
            _byDbf = new Dictionary<int, Card>(Entries.Length);
            var aliasIds = new HashSet<string>(StringComparer.Ordinal);
            var removable = new List<string>();
            foreach (var entry in Entries)
            {
                if (!aliasIds.Add(entry.Id))
                    throw new InvalidDataException($"[{Meta}] alias {entry.Id} is listed twice");
                if (cards.ContainsKey(entry.Id))
                    removable.Add(entry.Id);
                Card canonical;
                if (entry.CanonicalDbf != 0)
                {
                    // 引擎自己的 FromAssetId 就是权威: 对局里给英雄装的技能正是走它解析的(807/725 特例、上游
                    // 老卡 ID 都在这条路上)。卡表 ID 和注册表 ID 不同, 所以按 dbf, 不按卡表的字符串。
                    canonical = Cards.FromAssetId(entry.CanonicalDbf)
                        ?? throw new InvalidDataException($"[{Meta}] alias {entry.Id}: no card carries asset id {entry.CanonicalDbf}");
                }
                else
                {
                    if (!cards.TryGetValue(entry.Canonical, out canonical))
                        throw new InvalidDataException($"[{Meta}] alias {entry.Id} -> {entry.Canonical}: canonical is not in the registry");
                    if (aliasIds.Contains(entry.Canonical))
                        throw new InvalidDataException($"[{Meta}] alias {entry.Id} -> {entry.Canonical}: canonical is itself an alias");
                }
                _byId.Add(entry.Id, canonical);
                _byDbf.Add(entry.Dbf, canonical);
            }
            // 生成规则不该放行注册表里已有的卡（皮肤没有行，硬币不该有行为）；真放行了（上游给了印制版的
            // 一张卡）就按归一定义删键，注册表里只剩正主。文本这一关在生成器（norm_text 后与正主一致），
            // 这里只核对类型和费用——引擎里存文本的写法（上游脚本 vs 卡表行）不同，逐字比会误伤。
            foreach (var id in removable)
            {
                var shadow = cards[id];
                var canonical = _byId[id];
                if (shadow.Type != canonical.Type || shadow.Cost != canonical.Cost)
                    throw new InvalidDataException(
                        $"[{Meta}] alias {id} shadows a registered card that is not a reprint of {canonical.Id}");
                ((Dictionary<string, Card>)cards).Remove(id);
            }
        }

        internal static Card FromId(string cardId) =>
            _byId != null && _byId.TryGetValue(cardId, out var card) ? card : null;

        internal static Card FromDbf(int dbf) =>
            _byDbf != null && _byDbf.TryGetValue(dbf, out var card) ? card : null;

        internal static Document Read(Stream stream)
        {
            if (stream == null) throw new InvalidDataException("Missing alias document " + Resource);
            using (stream)
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                return new Reader(Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length)).ReadDocument();
            }
        }

        private sealed class Reader
        {
            private readonly string _json;
            private int _at;

            internal Reader(string json) { _json = json; }

            internal Document ReadDocument()
            {
                var result = new Document();
                int schema = 0;
                var aliases = new List<Entry>(256);
                SkipSpace();
                Expect('{');
                do
                {
                    switch (Key())
                    {
                        case "schemaVersion": schema = Int(); break;
                        case "meta": result.Meta = Str(); break;
                        case "sourceBuild": Str(); break;      // 来源标记, 只留档不核对
                        case "sourceSha256": Str(); break;
                        case "aliases":
                            ReadArray(() =>
                            {
                                var entry = new Entry();
                                Expect('{');
                                do
                                {
                                    switch (Key())
                                    {
                                        case "id": entry.Id = Str(); break;
                                        case "dbf": entry.Dbf = Int(); break;
                                        case "canonical": entry.Canonical = Str(); break;
                                        case "canonicalDbf": entry.CanonicalDbf = Int(); break;
                                        default: throw Bad("unknown alias key");
                                    }
                                } while (Next('}'));
                                if (entry.Id == null || entry.Canonical == null || entry.Dbf == 0)
                                    throw Bad("alias row without id/dbf/canonical");
                                aliases.Add(entry);
                            });
                            break;
                        default: throw Bad("unknown key");
                    }
                } while (Next('}'));
                SkipSpace();
                if (_at != _json.Length) throw Bad("trailing data");
                if (schema != 1 || result.Meta != Meta)
                    throw new InvalidDataException("Invalid alias document for meta " + Meta);
                result.Aliases = aliases.ToArray();
                return result;
            }

            private void SkipSpace() { while (_at < _json.Length && char.IsWhiteSpace(_json[_at])) _at++; }

            private void Expect(char c)
            {
                SkipSpace();
                if (_at >= _json.Length || _json[_at] != c) throw Bad($"expected '{c}'");
                _at++;
            }

            /// <summary>吃掉元素间的逗号；遇到数组/对象的收尾字符就返回 false（不消费）。</summary>
            private bool Next(char close)
            {
                SkipSpace();
                if (_at < _json.Length && _json[_at] == close) { _at++; return false; }
                if (_at < _json.Length && _json[_at] == ',') { _at++; return true; }
                throw Bad($"expected ',' or '{close}'");
            }

            private string Key()
            {
                SkipSpace();
                if (_at >= _json.Length || _json[_at] != '"') throw Bad("expected a key");
                var key = Str();
                SkipSpace();
                if (_at >= _json.Length || _json[_at] != ':') throw Bad("expected ':' after a key");
                _at++;
                return key;
            }

            private string Str()
            {
                SkipSpace();
                if (_at >= _json.Length || _json[_at] != '"') throw Bad("expected a string");
                _at++;
                var start = _at;
                while (_at < _json.Length && _json[_at] != '"')
                {
                    if (_json[_at] == '\\') throw Bad("escapes are not used in the alias document");
                    _at++;
                }
                if (_at >= _json.Length) throw Bad("unterminated string");
                var value = _json.Substring(start, _at - start);
                _at++;
                return value;
            }

            private int Int()
            {
                SkipSpace();
                var start = _at;
                while (_at < _json.Length && (char.IsDigit(_json[_at]) || (_at == start && _json[_at] == '-'))) _at++;
                if (_at == start || !int.TryParse(_json.Substring(start, _at - start), out var value))
                    throw Bad("expected an integer");
                return value;
            }

            private void ReadArray(Action readItem)
            {
                Expect('[');
                SkipSpace();
                if (_at < _json.Length && _json[_at] == ']') { _at++; return; }
                while (true)
                {
                    readItem();
                    if (!Next(']')) return;
                }
            }

            private InvalidDataException Bad(string what)
            {
                var line = 1;
                for (var i = 0; i < _at && i < _json.Length; i++) if (_json[i] == '\n') line++;
                return new InvalidDataException($"[{Meta}] {what} at offset {_at} (line {line})");
            }
        }
    }
}
