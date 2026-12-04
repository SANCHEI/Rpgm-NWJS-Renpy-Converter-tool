using System;

namespace Microsoft.VisualStudio.TestTools.UnitTesting
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TestClassAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestMethodAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestInitializeAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestCleanupAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ExpectedExceptionAttribute : Attribute
    {
        public Type ExceptionType { get; }
        public ExpectedExceptionAttribute(Type exceptionType)
        {
            ExceptionType = exceptionType;
        }
    }

    public static class Assert
    {
        public static void IsTrue(bool condition)
        {
            if (!condition) throw new AssertFailedException("Expected true but was false.");
        }

        public static void IsFalse(bool condition)
        {
            if (condition) throw new AssertFailedException("Expected false but was true.");
        }

        public static void AreEqual<T>(T expected, T actual)
        {
            if (!Equals(expected, actual))
                throw new AssertFailedException($"Expected {expected} but was {actual}.");
        }

        public static void AreEqual<T>(T expected, T actual, string message)
        {
            if (!Equals(expected, actual))
                throw new AssertFailedException($"{message} Expected {expected} but was {actual}.");
        }

        public static void IsNotNull(object obj)
        {
            if (obj == null) throw new AssertFailedException("Expected not null but was null.");
        }

        public static void IsNull(object obj)
        {
            if (obj != null) throw new AssertFailedException("Expected null but was not null.");
        }

        public static void ThrowsException<T>(Action action) where T : Exception
        {
            try
            {
                action();
                throw new AssertFailedException($"Expected {typeof(T).Name} but no exception was thrown.");
            }
            catch (T)
            {
                // Expected exception
            }
            catch (Exception ex)
            {
                throw new AssertFailedException($"Expected {typeof(T).Name} but got {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    [Serializable]
    public sealed class AssertFailedException : Exception
    {
        public AssertFailedException() { }
        public AssertFailedException(string message) : base(message) { }
        public AssertFailedException(string message, Exception inner) : base(message, inner) { }
    }
}
