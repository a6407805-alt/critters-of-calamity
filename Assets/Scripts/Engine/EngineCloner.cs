using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace CrittersOfCalamity.Engine
{
    /// <summary>
    /// A deep copy of a whole game (since 0.9.3), for the bots: they try a move on a copy and look at the result.
    /// Rulebook definitions never change during a game, so they are shared instead of copied; event listeners outside the
    /// engine (the screen, the sounds) are dropped, so nothing a copy does reaches the board or the HUD.
    /// </summary>
    public static class EngineCloner
    {
        sealed class RefEq : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }

        static readonly Dictionary<Type, FieldInfo[]> _fields = new Dictionary<Type, FieldInfo[]>();
        static readonly Dictionary<Type, bool> _shared = new Dictionary<Type, bool>();
        static readonly Dictionary<Type, Action<object, object, Dictionary<object, object>>> _copiers = new Dictionary<Type, Action<object, object, Dictionary<object, object>>>();
        static readonly MethodInfo _cMethod = typeof(EngineCloner).GetMethod(nameof(C), BindingFlags.Static | BindingFlags.NonPublic);
        static readonly MethodInfo _slowMethod = typeof(EngineCloner).GetMethod(nameof(SlowField), BindingFlags.Static | BindingFlags.NonPublic);

        public static CrittersGameEngine Copy(CrittersGameEngine e)
        {
            var map = new Dictionary<object, object>(new RefEq());
            var copy = (CrittersGameEngine)C(e, map);
            copy.Quiet = true;   // a lookahead copy: its log lines would flood the console
            return copy;
        }

        static bool Shared(Type t)
        {
            if (_shared.TryGetValue(t, out var s)) return s;
            s = t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || typeof(Delegate).IsAssignableFrom(t) ||
                typeof(Type).IsAssignableFrom(t) || typeof(MemberInfo).IsAssignableFrom(t) ||
                t.Name.EndsWith("Definition") || t.Name.EndsWith("Def") || t.Name == "AbilitySpec" || t.Name.StartsWith("Func`") ||
                t.Name.StartsWith("Action`") || t.Name == "MutationInfo" || typeof(UnityEngine.Object).IsAssignableFrom(t);
            _shared[t] = s;
            return s;
        }

        static readonly Dictionary<Type, bool> _rehash = new Dictionary<Type, bool>();
        static bool NeedsRehash(Type t)
        {
            if (_rehash.TryGetValue(t, out var r)) return r;
            var g = t.GetGenericTypeDefinition();
            r = false;
            if (g == typeof(Dictionary<,>) || g == typeof(HashSet<>))
            {
                var k = t.GetGenericArguments()[0];
                r = !k.IsValueType && k != typeof(string) && !Shared(k);
            }
            _rehash[t] = r;
            return r;
        }

        static FieldInfo[] Fields(Type t)
        {
            if (_fields.TryGetValue(t, out var f)) return f;
            var l = new List<FieldInfo>();
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
                foreach (var fi in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) l.Add(fi);
            f = l.ToArray();
            _fields[t] = f;
            return f;
        }

        static object C(object o, Dictionary<object, object> map)
        {
            if (o == null) return null;
            var t = o.GetType();
            if (Shared(t)) return typeof(Delegate).IsAssignableFrom(t) ? null : o;
            if (t.IsValueType) return CStruct(o, map);
            if (map.TryGetValue(o, out var done)) return done;
            if (t.IsArray)
            {
                var a = (Array)o;
                var et = t.GetElementType();
                var b = (Array)a.Clone();
                map[o] = b;
                if (!(et.IsPrimitive || et.IsEnum || et == typeof(string)))
                    for (int i = 0; i < a.Length; i++) b.SetValue(C(a.GetValue(i), map), i);
                return b;
            }
            // a Dictionary or HashSet keyed by objects that get copied (units, say) hashes by identity: copying its buckets as they
            // are would leave every key under its old hash, so build it again from its entries
            if (t.IsGenericType && NeedsRehash(t))
            {
                var fresh = Activator.CreateInstance(t);
                map[o] = fresh;
                if (o is System.Collections.IDictionary d)
                {
                    var nd = (System.Collections.IDictionary)fresh;
                    foreach (System.Collections.DictionaryEntry de in d) nd[C(de.Key, map)] = C(de.Value, map);
                }
                else
                {
                    var add = t.GetMethod("Add");
                    foreach (var x in (System.Collections.IEnumerable)o) add.Invoke(fresh, new[] { C(x, map) });
                }
                return fresh;
            }
#pragma warning disable SYSLIB0050
            var n = FormatterServices.GetUninitializedObject(t);
#pragma warning restore SYSLIB0050
            map[o] = n;
            Copier(t)(o, n, map);
            return n;
        }

        static Action<object, object, Dictionary<object, object>> Copier(Type t)
        {
            if (_copiers.TryGetValue(t, out var a)) return a;
            var src = Expression.Parameter(typeof(object));
            var dst = Expression.Parameter(typeof(object));
            var map = Expression.Parameter(typeof(Dictionary<object, object>));
            var s = Expression.Variable(t);
            var d = Expression.Variable(t);
            var body = new List<Expression> { Expression.Assign(s, Expression.Convert(src, t)), Expression.Assign(d, Expression.Convert(dst, t)) };
            foreach (var fi in Fields(t))
            {
                var ft = fi.FieldType;
                if (fi.IsInitOnly || (ft.IsValueType && !ft.IsPrimitive && !ft.IsEnum) || typeof(Delegate).IsAssignableFrom(ft) || ft == typeof(object) || ft.IsInterface || ft.IsAbstract)
                {
                    body.Add(Expression.Call(_slowMethod, Expression.Constant(fi), src, dst, map));
                    continue;
                }
                var sf = Expression.Field(s, fi);
                var df = Expression.Field(d, fi);
                if (ft.IsPrimitive || ft.IsEnum || ft == typeof(string)) body.Add(Expression.Assign(df, sf));
                else body.Add(Expression.Assign(df, Expression.Convert(Expression.Call(_cMethod, Expression.Convert(sf, typeof(object)), map), ft)));
            }
            a = Expression.Lambda<Action<object, object, Dictionary<object, object>>>(Expression.Block(new[] { s, d }, body), src, dst, map).Compile();
            _copiers[t] = a;
            return a;
        }

        static void SlowField(FieldInfo fi, object o, object n, Dictionary<object, object> map)
        {
            var v = fi.GetValue(o);
            if (v == null) return;
            var ft = v.GetType();
            if (typeof(Delegate).IsAssignableFrom(ft))
            {
                // the engine's own wired-in callbacks are copied too (pointing at the new engine); outside listeners are dropped
                var d = (Delegate)v;
                if (d.Target != null && map.TryGetValue(d.Target, out var nt) && d.GetInvocationList().Length == 1)
                    fi.SetValue(n, Delegate.CreateDelegate(ft, nt, d.Method, false));
                return;
            }
            if (ft.IsValueType && !ft.IsPrimitive && !ft.IsEnum) { fi.SetValue(n, CStruct(v, map)); return; }
            fi.SetValue(n, C(v, map));
        }

        static object CStruct(object v, Dictionary<object, object> map)
        {
            var t = v.GetType();
            bool plain = true;
            foreach (var fi in Fields(t))
            {
                var ft = fi.FieldType;
                if (!(ft.IsPrimitive || ft.IsEnum || ft == typeof(string))) { plain = false; break; }
            }
            if (plain) return v;
            object box = v;
            foreach (var fi in Fields(t))
            {
                var x = fi.GetValue(box);
                if (x == null) continue;
                var xt = x.GetType();
                if (xt.IsValueType && !xt.IsPrimitive && !xt.IsEnum) fi.SetValue(box, CStruct(x, map));
                else if (!typeof(Delegate).IsAssignableFrom(xt)) fi.SetValue(box, C(x, map));
            }
            return box;
        }
    }
}
