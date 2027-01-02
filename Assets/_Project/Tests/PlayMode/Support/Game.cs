using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;

namespace MetalShift.Tests
{
    /// <summary>
    /// Reaches the game's classes by name. Test assemblies cannot reference Assembly-CSharp, where the game scripts
    /// live. A renamed member fails the tests that use it with a clear message, and never stops the project compiling.
    /// </summary>
    static class Game
    {
        const string Namespace = "TransformersUltimateBattle.";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        public static Type TypeOf(string name)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = assembly.GetType(Namespace + name);
                if (found != null)
                {
                    return found;
                }
            }

            throw new AssertionException("The game has no class called " + name + ". If it was renamed, update the tests.");
        }

        /// <summary>Reads a property or field, private ones included.</summary>
        public static T Get<T>(this object target, string member)
        {
            return (T)Read(target.GetType(), target, member);
        }

        /// <summary>A value as text. Enums give their name, and an empty value gives "none".</summary>
        public static string Text(this object target, string member)
        {
            object value = Read(target.GetType(), target, member);
            return value == null ? "none" : value.ToString();
        }

        public static void Set(this object target, string member, object value)
        {
            Write(target.GetType(), target, member, value);
        }

        public static object Call(this object target, string method, params object[] args)
        {
            return Invoke(target.GetType(), target, method, args);
        }

        public static T GetStatic<T>(string type, string member)
        {
            return (T)Read(TypeOf(type), null, member);
        }

        public static void SetStatic(string type, string member, object value)
        {
            Write(TypeOf(type), null, member, value);
        }

        public static object CallStatic(string type, string method, params object[] args)
        {
            return Invoke(TypeOf(type), null, method, args);
        }

        static object Read(Type type, object target, string member)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                PropertyInfo property = current.GetProperty(member, Any);
                if (property != null)
                {
                    return Unwrap(() => property.GetValue(target));
                }

                FieldInfo field = current.GetField(member, Any);
                if (field != null)
                {
                    return field.GetValue(target);
                }
            }

            throw Missing(type, member);
        }

        static void Write(Type type, object target, string member, object value)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(member, Any);
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }
            }

            throw Missing(type, member);
        }

        static object Invoke(Type type, object target, string method, object[] args)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                foreach (MethodInfo candidate in current.GetMethods(Any))
                {
                    if (candidate.Name == method && Fits(candidate.GetParameters(), args))
                    {
                        return Unwrap(() => candidate.Invoke(target, args));
                    }
                }
            }

            throw Missing(type, method + "(" + args.Length + " values)");
        }

        static bool Fits(ParameterInfo[] parameters, object[] args)
        {
            if (parameters.Length != args.Length)
            {
                return false;
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != null && !parameters[i].ParameterType.IsInstanceOfType(args[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Shows the game's own error instead of a reflection one.</summary>
        static object Unwrap(Func<object> action)
        {
            try
            {
                return action();
            }
            catch (TargetInvocationException wrapped) when (wrapped.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(wrapped.InnerException).Throw();
                throw;
            }
        }

        static Exception Missing(Type type, string member)
        {
            return new AssertionException(type.Name + " has no " + member + ". If it was renamed, update the tests.");
        }
    }

    /// <summary>Counts how often a game event with one value fires, and keeps the last value as text.</summary>
    abstract class EventProbe
    {
        public int Count { get; protected set; }
        public string Last { get; protected set; } = "none";

        public static EventProbe On(object target, string eventName)
        {
            EventInfo source = target.GetType().GetEvent(eventName);
            Assert.That(source, Is.Not.Null, target.GetType().Name + " has no event called " + eventName + ".");
            Type value = source.EventHandlerType.GetGenericArguments()[0];
            var probe = (EventProbe)Activator.CreateInstance(typeof(Probe<>).MakeGenericType(value));
            source.AddEventHandler(target, Delegate.CreateDelegate(source.EventHandlerType, probe, "Record"));
            return probe;
        }

        sealed class Probe<T> : EventProbe
        {
            public void Record(T value)
            {
                Count++;
                Last = value.ToString();
            }
        }
    }
}
