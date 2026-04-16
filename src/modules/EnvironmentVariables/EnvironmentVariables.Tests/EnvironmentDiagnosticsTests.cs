// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Linq;

using EnvironmentVariablesUILib.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EnvironmentVariables.Tests
{
    [TestClass]
    public class EnvironmentDiagnosticsTests
    {
        [TestMethod]
        public void RunAllChecks_ReturnsResults()
        {
            var results = EnvironmentDiagnostics.RunAllChecks();
            Assert.IsNotNull(results);
            Assert.AreEqual(4, results.Count);
        }

        [TestMethod]
        public void RunAllChecks_AllHaveCheckNames()
        {
            var results = EnvironmentDiagnostics.RunAllChecks();
            foreach (var result in results)
            {
                Assert.IsFalse(string.IsNullOrEmpty(result.CheckName));
            }
        }

        [TestMethod]
        public void RunAllChecks_AllHaveMessages()
        {
            var results = EnvironmentDiagnostics.RunAllChecks();
            foreach (var result in results)
            {
                Assert.IsFalse(string.IsNullOrEmpty(result.Message));
            }
        }

        [TestMethod]
        public void CheckDuplicatePathEntries_ReturnsNonNull()
        {
            var result = EnvironmentDiagnostics.CheckDuplicatePathEntries();
            Assert.IsNotNull(result);
            Assert.AreEqual("Duplicate PATH entries", result.CheckName);
        }

        [TestMethod]
        public void CheckBrokenPathEntries_ReturnsNonNull()
        {
            var result = EnvironmentDiagnostics.CheckBrokenPathEntries();
            Assert.IsNotNull(result);
            Assert.AreEqual("Broken PATH entries", result.CheckName);
        }

        [TestMethod]
        public void CheckShadowedTools_ReturnsNonNull()
        {
            var result = EnvironmentDiagnostics.CheckShadowedTools();
            Assert.IsNotNull(result);
            Assert.AreEqual("Shadowed tools", result.CheckName);
        }

        [TestMethod]
        public void CheckShellHookInstallation_ReturnsNonNull()
        {
            var result = EnvironmentDiagnostics.CheckShellHookInstallation();
            Assert.IsNotNull(result);
            Assert.AreEqual("Shell hook installation", result.CheckName);
        }

        [TestMethod]
        public void DiagnosticResult_StatusIcon_OK()
        {
            var result = new EnvironmentDiagnostics.DiagnosticResult
            {
                Status = EnvironmentDiagnostics.CheckStatus.OK,
            };
            Assert.AreEqual("\uE73E", result.StatusIcon);
        }

        [TestMethod]
        public void DiagnosticResult_StatusIcon_Warning()
        {
            var result = new EnvironmentDiagnostics.DiagnosticResult
            {
                Status = EnvironmentDiagnostics.CheckStatus.Warning,
            };
            Assert.AreEqual("\uE7BA", result.StatusIcon);
        }

        [TestMethod]
        public void DiagnosticResult_StatusIcon_Error()
        {
            var result = new EnvironmentDiagnostics.DiagnosticResult
            {
                Status = EnvironmentDiagnostics.CheckStatus.Error,
            };
            Assert.AreEqual("\uE711", result.StatusIcon);
        }

        [TestMethod]
        public void DiagnosticResult_DefaultDetails_IsInitialized()
        {
            var result = new EnvironmentDiagnostics.DiagnosticResult();
            Assert.IsNotNull(result.Details);
            Assert.AreEqual(0, result.Details.Count);
        }
    }
}
