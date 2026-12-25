using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HommClone.AI;

namespace BattleLab
{
    /// <summary>
    /// Copies objects between two versions of the game's types, field by field and by name. Enum values are matched by name too,
    /// because their numbers change when the game grows. The copying code is compiled once per type, so that it is fast.
    /// </summary>
    public sealed class Translator
    {
        private const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance;
        private const BindingFlags Everything = Public | BindingFlags.NonPublic;

        private readonly ConcurrentDictionary<(Type, Type), Func<object, object>> _copiers = new ConcurrentDictionary<(Type, Type), Func<object, object>>();

        public object Translate(object source, Type target)
        {
            return source == null ? null : _copiers.GetOrAdd((source.GetType(), target), key => CreateCopier(key.Item1, key.Item2))(source);
        }

        private Func<object, object> CreateCopier(Type from, Type to)
        {
            if (from == to) return source => source;
            if (from.IsArray) return source => CopyArray((Array)source, to);
            if (typeof(IList).IsAssignableFrom(from) && to.IsGenericType) return source => CopyList((IList)source, to);
            // Boards and stacks have public fields only for what they describe. The others (fire, clouds, mines) keep theirs private
            bool isPlain = from.Name.StartsWith("Virtual") || from == typeof(MinimaxAction) || to == typeof(MinimaxAction);
            return isPlain ? CompileCopier(from, to) : source => CopyDeeply(source, to);
        }

        private Array CopyArray(Array source, Type to)
        {
            Type element = to.GetElementType();
            if (source.GetType() == to) return (Array)source.Clone();
            Array result = Array.CreateInstance(element, source.Length);
            for (int i = 0; i < source.Length; i++) result.SetValue(TranslateValue(source.GetValue(i), element), i);
            return result;
        }

        private IList CopyList(IList source, Type to)
        {
            var result = (IList)Activator.CreateInstance(to);
            Type element = to.GetGenericArguments()[0];
            foreach (object item in source) result.Add(TranslateValue(item, element));
            return result;
        }

        private object TranslateValue(object value, Type to)
        {
            if (value == null || value.GetType() == to) return value;
            if (to.IsEnum) return Enum.ToObject(to, EnumMap.Get(value.GetType(), to).Map(Convert.ToUInt64(value)));
            return Translate(value, to);
        }

        private object CopyDeeply(object source, Type to)
        {
            // The constructor also fills in what only the other version has
            ConstructorInfo sized = to.GetConstructor(new[] { typeof(int), typeof(int) });
            object result = sized != null ? sized.Invoke(new object[] { Referee.Width, Referee.Height })
                : to.GetConstructor(Type.EmptyTypes) != null ? Activator.CreateInstance(to) : RuntimeHelpers.GetUninitializedObject(to);
            foreach (FieldInfo field in source.GetType().GetFields(Everything))
            {
                FieldInfo target = to.GetField(field.Name, Everything);
                if (target == null) continue;
                object value = field.GetValue(source);
                if (value is Array array) value = CopyArray(array, target.FieldType);
                else value = TranslateValue(value, target.FieldType);
                target.SetValue(result, value);
            }
            return result;
        }

        private Func<object, object> CompileCopier(Type from, Type to)
        {
            ParameterExpression input = Expression.Parameter(typeof(object));
            ParameterExpression source = Expression.Variable(from), result = Expression.Variable(to);
            var body = new List<Expression> { Expression.Assign(source, Expression.Convert(input, from)), Expression.Assign(result, Expression.New(to)) };
            AddFields(body, source, result);
            if (from == typeof(VirtualSpell)) AddUnknownSpellCheck(body, source, result);
            body.Add(Expression.Convert(result, typeof(object)));
            return Expression.Lambda<Func<object, object>>(Expression.Block(new[] { source, result }, body), input).Compile();
        }

        private void AddFields(List<Expression> body, Expression source, Expression result)
        {
            foreach (FieldInfo field in source.Type.GetFields(Public))
            {
                FieldInfo target = result.Type.GetField(field.Name, Public);
                if (target == null || target.IsInitOnly) continue;
                Expression value = Expression.Field(source, field), place = Expression.Field(result, target);
                Type a = field.FieldType, b = target.FieldType;
                if (a == b) body.Add(Expression.Assign(place, value));
                else if (a.IsEnum && b.IsEnum) body.Add(Expression.Assign(place, MapEnum(value, b)));
                else if (a.IsPrimitive && b.IsPrimitive && a != typeof(bool) && b != typeof(bool)) body.Add(Expression.Assign(place, Expression.Convert(value, b)));
                else if (a.IsValueType && b.IsValueType && !a.IsPrimitive && !b.IsPrimitive) AddFields(body, value, place);
                else if (!a.IsValueType && !b.IsValueType)
                {
                    Expression translated = Expression.Call(Expression.Constant(this), nameof(Translate), null, Expression.Convert(value, typeof(object)), Expression.Constant(b, typeof(Type)));
                    body.Add(Expression.Assign(place, Expression.Convert(translated, b)));
                }
            }
        }

        private static Expression MapEnum(Expression value, Type to)
        {
            Expression number = Expression.Convert(Expression.Convert(value, Enum.GetUnderlyingType(value.Type)), typeof(ulong));
            Expression mapped = Expression.Call(Expression.Constant(EnumMap.Get(value.Type, to)), nameof(EnumMap.Map), null, number);
            return Expression.Convert(Expression.Convert(mapped, Enum.GetUnderlyingType(to)), to);
        }

        /// <summary>
        /// A spell of which the other version does not know the id, shape or kind becomes one that it never casts.
        /// </summary>
        private static void AddUnknownSpellCheck(List<Expression> body, Expression source, Expression result)
        {
            FieldInfo kind = result.Type.GetField("kind");
            if (kind == null) return;
            Expression isUnknown = Expression.Constant(false);
            foreach (string name in new[] { "id", "shape", "kind" })
            {
                FieldInfo target = result.Type.GetField(name);
                if (target == null) continue;
                Expression had = Expression.NotEqual(Expression.Field(source, name), Expression.Default(source.Type.GetField(name).FieldType));
                Expression lost = Expression.Equal(Expression.Field(result, target), Expression.Default(target.FieldType));
                isUnknown = Expression.OrElse(isUnknown, Expression.AndAlso(had, lost));
            }
            body.Add(Expression.IfThen(isUnknown, Expression.Assign(Expression.Field(result, kind), Expression.Default(kind.FieldType))));
        }

        public static Func<object, int, object, object> CompileSearch(MethodInfo method)
        {
            ParameterExpression board = Expression.Parameter(typeof(object)), id = Expression.Parameter(typeof(int)), settings = Expression.Parameter(typeof(object));
            ParameterInfo[] parameters = method.GetParameters();
            Expression call = Expression.Call(method, Expression.Convert(board, parameters[0].ParameterType), id, Expression.Convert(settings, parameters[2].ParameterType));
            return Expression.Lambda<Func<object, int, object, object>>(Expression.Convert(call, typeof(object)), board, id, settings).Compile();
        }

        public static Action<object> CompileCall(MethodInfo method)
        {
            ParameterExpression target = Expression.Parameter(typeof(object));
            return Expression.Lambda<Action<object>>(Expression.Call(Expression.Convert(target, method.DeclaringType), method), target).Compile();
        }

        /// <summary>
        /// Numbers of one enum in another version of it. Values that the other version lacks become 0, and lacking flags are dropped.
        /// </summary>
        private sealed class EnumMap
        {
            private static readonly ConcurrentDictionary<(Type, Type), EnumMap> Maps = new ConcurrentDictionary<(Type, Type), EnumMap>();

            private readonly Dictionary<ulong, ulong> _values = new Dictionary<ulong, ulong>();
            private readonly bool _isFlags;

            public static EnumMap Get(Type from, Type to) => Maps.GetOrAdd((from, to), key => new EnumMap(key.Item1, key.Item2));

            private EnumMap(Type from, Type to)
            {
                _isFlags = from.IsDefined(typeof(FlagsAttribute), false);
                Dictionary<string, ulong> known = Enum.GetNames(to).ToDictionary(name => name, name => Convert.ToUInt64(Enum.Parse(to, name)));
                foreach (string name in Enum.GetNames(from))
                {
                    if (known.TryGetValue(name, out ulong number)) _values[Convert.ToUInt64(Enum.Parse(from, name))] = number;
                }
            }

            public ulong Map(ulong value)
            {
                if (!_isFlags) return _values.TryGetValue(value, out ulong number) ? number : 0UL;
                ulong result = 0UL;
                for (; value != 0UL; value &= value - 1UL)
                {
                    if (_values.TryGetValue(value & (~value + 1UL), out ulong flag)) result |= flag;
                }
                return result;
            }
        }
    }
}
