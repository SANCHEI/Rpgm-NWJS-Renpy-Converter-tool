using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    /// <summary>
    /// Simple test runner that discovers and runs all [TestMethod] methods
    /// in the test assembly. Used when MSTest runner is not available.
    /// </summary>
    public static class TestRunner
    {
        public static int Main()
        {
            int passed = 0;
            int failed = 0;
            int total = 0;

            var testTypes = Assembly.GetExecutingAssembly()
                .GetTypes()
                .Where(t => t.IsClass && t.GetCustomAttributes(typeof(TestClassAttribute), false).Length > 0)
                .ToList();

            foreach (var testType in testTypes)
            {
                Console.WriteLine($"=== {testType.Name} ===");
                var instance = Activator.CreateInstance(testType);
                var methods = testType.GetMethods()
                    .Where(m => m.GetCustomAttributes(typeof(TestMethodAttribute), false).Length > 0)
                    .ToList();

                foreach (var method in methods)
                {
                    total++;

                    // Run TestInitialize if present
                    var initMethod = testType.GetMethods()
                        .FirstOrDefault(m => m.GetCustomAttributes(typeof(TestInitializeAttribute), false).Length > 0);
                    if (initMethod != null)
                        initMethod.Invoke(instance, null);

                    try
                    {
                        // Check for ExpectedException attribute
                        var expectedExceptionAttr = method.GetCustomAttributes(typeof(ExpectedExceptionAttribute), false).FirstOrDefault();
                        if (expectedExceptionAttr != null)
                        {
                            try
                            {
                                method.Invoke(instance, null);
                                // No exception was thrown but one was expected
                                failed++;
                                Console.WriteLine($"  FAIL: {method.Name} - Expected {((ExpectedExceptionAttribute)expectedExceptionAttr).ExceptionType.Name} but no exception was thrown.");
                                continue;
                            }
                            catch (TargetInvocationException ex)
                            {
                                var expectedType = ((ExpectedExceptionAttribute)expectedExceptionAttr).ExceptionType;
                                if (expectedType.IsInstanceOfType(ex.InnerException))
                                {
                                    passed++;
                                    Console.WriteLine($"  PASS: {method.Name}");
                                    continue;
                                }
                                else
                                {
                                    failed++;
                                    Console.WriteLine($"  FAIL: {method.Name} - Expected {expectedType.Name} but got {ex.InnerException.GetType().Name}: {ex.InnerException.Message}");
                                    continue;
                                }
                            }
                            catch (Exception ex)
                            {
                                var expectedType = ((ExpectedExceptionAttribute)expectedExceptionAttr).ExceptionType;
                                if (expectedType.IsInstanceOfType(ex))
                                {
                                    passed++;
                                    Console.WriteLine($"  PASS: {method.Name}");
                                    continue;
                                }
                                else
                                {
                                    failed++;
                                    Console.WriteLine($"  FAIL: {method.Name} - Expected {expectedType.Name} but got {ex.GetType().Name}: {ex.Message}");
                                    continue;
                                }
                            }
                        }

                        method.Invoke(instance, null);
                        passed++;
                        Console.WriteLine($"  PASS: {method.Name}");
                    }
                    catch (TargetInvocationException ex)
                    {
                        failed++;
                        Console.WriteLine($"  FAIL: {method.Name} - {ex.InnerException?.Message ?? ex.Message}");
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        Console.WriteLine($"  FAIL: {method.Name} - {ex.Message}");
                    }
                    finally
                    {
                        // Run TestCleanup if present
                        var cleanupMethod = testType.GetMethods()
                            .FirstOrDefault(m => m.GetCustomAttributes(typeof(TestCleanupAttribute), false).Length > 0);
                        if (cleanupMethod != null)
                            cleanupMethod.Invoke(instance, null);
                    }
                }
                Console.WriteLine();
            }

            Console.WriteLine($"================================");
            Console.WriteLine($"Total: {total}, Passed: {passed}, Failed: {failed}");
            Console.WriteLine($"================================");

            return failed > 0 ? 1 : 0;
        }
    }
}
