// 快照类型只从引擎已有类型中绑定，外部数据只能引用固定编号。
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using SabberStoneCore.Model.Events;

namespace SabberStoneCore.Model.Snapshots
{
    // Closed engine-owned schema. Input cannot name/load CLR types, assemblies or methods.
    // Field-layout fingerprints reject incompatible engine revisions instead of losing new state.
    internal static class SnapshotSchema
    {
        private static readonly ConcurrentDictionary<Type, FieldInfo[]> FieldCache = new ConcurrentDictionary<Type, FieldInfo[]>();
        private static readonly Type[] Types = Bind(SnapshotTypeNames.Published,
            typeof(Game).Assembly.GetTypes()
                .Concat(new[] { typeof(bool), typeof(byte), typeof(int), typeof(long), typeof(ulong), typeof(float),
                    typeof(double), typeof(string), typeof(object), typeof(DateTime), typeof(TimeSpan),
                    typeof(List<>), typeof(Dictionary<,>), typeof(Queue<>), typeof(Stack<>), typeof(HashSet<>),
                    typeof(KeyValuePair<,>), typeof(ValueTuple<,>), typeof(ValueTuple<,,>), typeof(Nullable<>),
                    typeof(System.Collections.ObjectModel.ReadOnlyCollection<>), typeof(System.Collections.ObjectModel.ReadOnlyDictionary<,>) })
                .Concat(RegisteredDefinitionTypes()).Distinct());

        // 名单来自编译进引擎的固定表，不能让快照内容决定装载哪个类型。
        internal static Type[] Bind(IEnumerable<string> names, IEnumerable<Type> available)
        {
            var byName = available.Where(t => t.FullName != null).ToDictionary(t => t.FullName, StringComparer.Ordinal);
            var result = new List<Type>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in names)
            {
                if (string.IsNullOrEmpty(name) || !seen.Add(name))
                    throw new SerializationException("Duplicate or empty snapshot type: " + name);
                if (!byName.TryGetValue(name, out Type resolved))
                    throw new SerializationException("Missing snapshot type: " + name);
                result.Add(resolved);
            }
            return result.ToArray();
        }

        private static readonly Dictionary<Type, int> TypeIds = Types.Select((t, i) => (t, i)).ToDictionary(p => p.t, p => p.i);
        internal static readonly string Fingerprint = Hash(string.Join("\n", Types.Select(t => t.FullName + ":" +
            string.Join(",", Fields(t).Select(f => f.DeclaringType.FullName + "." + f.Name + ":" + f.FieldType)))));

        // 闭合泛型不在程序集类型清单中，从已安装的卡牌定义图补齐。
        private static IEnumerable<Type> RegisteredDefinitionTypes()
        {
            var types = new HashSet<Type>();
            var seen = new HashSet<object>(ReferenceEquality.Instance);
            void Visit(object value)
            {
                if (value == null || value is string || value is Delegate || !seen.Add(value)) return;
                if (value is IDictionary dictionary)
                {
                    foreach (DictionaryEntry entry in dictionary) { Visit(entry.Key); Visit(entry.Value); }
                    return;
                }
                if (value is IEnumerable items && (value.GetType().IsArray || value.GetType().Assembly != typeof(Game).Assembly))
                {
                    foreach (object item in items) Visit(item);
                    return;
                }
                var type = value.GetType();
                if (!DefinitionObject(type) || type.IsEnum) return;
                if (type.Assembly == typeof(Game).Assembly) types.Add(type);
                foreach (var field in Fields(type)) Visit(field.GetValue(value));
            }
            foreach (var card in Cards.All) Visit(card);
            return types;
        }

        internal static bool DefinitionObject(Type type) => type.Assembly == typeof(Game).Assembly
            || type.IsGenericType && new[] { typeof(ValueTuple<,>), typeof(ValueTuple<,,>),
                typeof(KeyValuePair<,>), typeof(Nullable<>) }.Contains(type.GetGenericTypeDefinition());

        internal static FieldInfo[] Fields(Type type) => FieldCache.GetOrAdd(type, t => {
            var fields = new List<FieldInfo>();
            for (; t != null && t != typeof(object); t = t.BaseType)
                fields.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .Where(f => !f.IsDefined(typeof(NonSerializedAttribute)) && !(f.DeclaringType == typeof(GameEventBus) && f.Name == "<Trace>k__BackingField")));
            return fields.OrderBy(f => f.DeclaringType.FullName, StringComparer.Ordinal).ThenBy(f => f.Name, StringComparer.Ordinal).ToArray();
        });

        internal static int Id(Type type)
        {
            if (TypeIds.TryGetValue(type, out int id)) return id;
            throw new NotSupportedException("Unsupported snapshot state/continuation recipe: " + type.FullName);
        }

        internal static Type Type(int id)
        {
            if (id < 0 || id >= Types.Length) throw new SerializationException("Unknown snapshot type key.");
            return Types[id];
        }

        private static string Hash(string value)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }
    }
}
