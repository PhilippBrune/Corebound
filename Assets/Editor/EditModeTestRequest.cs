using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Heartforge.EditorTools
{
    // Runs the Edit Mode tests in Assets/Editor/Tests without the Test Runner window, so an agent
    // can run them and read the result: write "run" (or "run <part of a class name>") into
    // TestRequest.txt in the project root; every result goes to Editor.log behind [Tests].
    //
    // Why not TestRunnerApi: the test framework's assemblies are not auto-referenced, and this
    // project keeps its single compilation unit (no .asmdef, CLAUDE.md). Assembly-CSharp-Editor
    // does reference nunit.framework, so this calls the [SetUp]/[Test]/[TearDown] methods itself
    // and counts NUnit's assertion exceptions as failures. The window runs the same tests.
    [InitializeOnLoad]
    public static class EditModeTestRequest
    {
        private const string RequestFilePath = "TestRequest.txt";
        private const string TestNamespace = "Heartforge.Editor.Tests";
        private static double _nextPoll;

        static EditModeTestRequest()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.timeSinceStartup < _nextPoll)
            {
                return;
            }

            _nextPoll = EditorApplication.timeSinceStartup + 1.0;

            if (!File.Exists(RequestFilePath))
            {
                return;
            }

            string command;

            try
            {
                command = File.ReadAllText(RequestFilePath).Trim();
                File.WriteAllText(RequestFilePath, string.Empty);
            }
            catch (IOException)
            {
                return;
            }

            if (command.StartsWith("run", StringComparison.OrdinalIgnoreCase))
            {
                Run(command.Substring(3).Trim());
            }
        }

        [MenuItem("Heartforge/Tests/Run Edit Mode Tests (log)")]
        private static void RunFromMenu()
        {
            Run(string.Empty);
        }

        private static void Run(string classFilter)
        {
            var passed = 0;
            var failed = 0;
            var skipped = 0;
            Type[] types;

            try
            {
                types = typeof(EditModeTestRequest).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types.Where(type => type != null).ToArray();
            }

            var fixtures = types
                .Where(type => type.Namespace == TestNamespace && type.IsClass && !type.IsAbstract)
                .Where(type => classFilter.Length == 0 || type.Name.IndexOf(classFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(type => type.Name);

            foreach (var fixture in fixtures)
            {
                var methods = fixture.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                var setUp = methods.FirstOrDefault(method => HasAttribute(method, "SetUpAttribute"));
                var tearDown = methods.FirstOrDefault(method => HasAttribute(method, "TearDownAttribute"));
                var canConstruct = fixture.GetConstructor(Type.EmptyTypes) != null;

                foreach (var test in methods.Where(IsTestMethod).OrderBy(method => method.Name))
                {
                    // What this runner cannot run is named, never silently left out of the count:
                    // parameterised and [UnityTest] methods, [Ignore], and fixtures without a
                    // parameterless constructor. The Test Runner window runs those.
                    var reason = !canConstruct ? "no parameterless constructor"
                        : HasAttribute(test, "IgnoreAttribute") ? "[Ignore]"
                        : test.GetParameters().Length > 0 || !HasAttribute(test, "TestAttribute") ? "needs the Test Runner window"
                        : null;

                    if (reason != null)
                    {
                        skipped++;
                        Debug.Log("[Tests] SKIP " + fixture.Name + "." + test.Name + " (" + reason + ")");
                        continue;
                    }

                    var instance = Activator.CreateInstance(fixture);
                    var failure = Invoke(instance, setUp) ?? Invoke(instance, test);
                    var tearDownFailure = Invoke(instance, tearDown);
                    failure = failure ?? tearDownFailure;

                    if (failure == null)
                    {
                        passed++;
                        Debug.Log("[Tests] PASS " + fixture.Name + "." + test.Name);
                    }
                    else
                    {
                        failed++;
                        Debug.LogWarning("[Tests] FAIL " + fixture.Name + "." + test.Name + ": " + failure);
                    }
                }
            }

            Debug.Log("[Tests] " + passed + " passed, " + failed + " failed, " + skipped + " skipped" + (classFilter.Length > 0 ? " (filter \"" + classFilter + "\")" : string.Empty));
        }

        private static bool IsTestMethod(MethodInfo method)
        {
            return HasAttribute(method, "TestAttribute") || HasAttribute(method, "TestCaseAttribute")
                || HasAttribute(method, "TestCaseSourceAttribute") || HasAttribute(method, "UnityTestAttribute");
        }

        private static string Invoke(object instance, MethodInfo method)
        {
            if (method == null)
            {
                return null;
            }

            try
            {
                method.Invoke(instance, null);
                return null;
            }
            catch (TargetInvocationException exception)
            {
                var inner = exception.InnerException ?? exception;
                return inner.GetType().Name + " " + inner.Message.Trim() + (inner is NUnit.Framework.AssertionException ? string.Empty : "\n" + inner.StackTrace);
            }
        }

        private static bool HasAttribute(MethodInfo method, string attributeName)
        {
            return method.GetCustomAttributes(true).Any(attribute => attribute.GetType().Name == attributeName);
        }
    }
}
