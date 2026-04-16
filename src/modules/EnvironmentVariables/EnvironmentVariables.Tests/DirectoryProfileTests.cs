// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Collections.Generic;
using System.Text.Json;

using EnvironmentVariablesUILib.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EnvironmentVariables.Tests
{
    [TestClass]
    public class DirectoryProfileTests
    {
        [TestMethod]
        public void DefaultValues_AreInitialized()
        {
            var profile = new DirectoryProfile();
            Assert.IsNotNull(profile.Env);
            Assert.IsNotNull(profile.PathPrepend);
            Assert.IsNotNull(profile.PathAppend);
            Assert.AreEqual("shell", profile.Scope);
        }

        [TestMethod]
        public void Validate_MissingName_ReturnsError()
        {
            var profile = new DirectoryProfile();
            var valid = profile.Validate(out var errors);
            Assert.IsFalse(valid);
            Assert.IsTrue(errors.Count > 0);
            Assert.IsTrue(errors[0].Contains("name"));
        }

        [TestMethod]
        public void Validate_ValidProfile_ReturnsTrue()
        {
            var profile = new DirectoryProfile { Name = "test-project" };
            var valid = profile.Validate(out var errors);
            Assert.IsTrue(valid);
            Assert.AreEqual(0, errors.Count);
        }

        [TestMethod]
        [DataRow("shell", true)]
        [DataRow("user", true)]
        [DataRow("Shell", true)]
        [DataRow("USER", true)]
        [DataRow(null, true)]
        [DataRow("", true)]
        public void Validate_ValidScopes_ReturnsTrue(string scope, bool expected)
        {
            var profile = new DirectoryProfile { Name = "test", Scope = scope };
            var valid = profile.Validate(out _);
            Assert.AreEqual(expected, valid);
        }

        [TestMethod]
        public void Validate_InvalidScope_ReturnsFalse()
        {
            var profile = new DirectoryProfile { Name = "test", Scope = "invalid" };
            var valid = profile.Validate(out var errors);
            Assert.IsFalse(valid);
            Assert.IsTrue(errors[0].Contains("scope"));
        }

        [TestMethod]
        public void IsShellScoped_DefaultScope_ReturnsTrue()
        {
            var profile = new DirectoryProfile { Name = "test" };
            Assert.IsTrue(profile.IsShellScoped);
        }

        [TestMethod]
        public void IsShellScoped_ExplicitShell_ReturnsTrue()
        {
            var profile = new DirectoryProfile { Name = "test", Scope = "shell" };
            Assert.IsTrue(profile.IsShellScoped);
        }

        [TestMethod]
        public void IsUserScoped_UserScope_ReturnsTrue()
        {
            var profile = new DirectoryProfile { Name = "test", Scope = "user" };
            Assert.IsTrue(profile.IsUserScoped);
            Assert.IsFalse(profile.IsShellScoped);
        }

        [TestMethod]
        public void GetResolvedPathPrepend_NullPaths_ReturnsEmpty()
        {
            var profile = new DirectoryProfile
            {
                Name = "test",
                PathPrepend = null,
            };
            var resolved = profile.GetResolvedPathPrepend();
            Assert.AreEqual(0, resolved.Count);
        }

        [TestMethod]
        public void GetResolvedPathPrepend_EmptyPaths_ReturnsEmpty()
        {
            var profile = new DirectoryProfile { Name = "test" };
            var resolved = profile.GetResolvedPathPrepend();
            Assert.AreEqual(0, resolved.Count);
        }

        [TestMethod]
        public void GetResolvedPathPrepend_AbsolutePaths_ReturnedAsIs()
        {
            var profile = new DirectoryProfile
            {
                Name = "test",
                PathPrepend = new List<string> { @"C:\tools\bin", @"D:\sdk" },
            };
            var resolved = profile.GetResolvedPathPrepend();
            Assert.AreEqual(2, resolved.Count);
            Assert.AreEqual(@"C:\tools\bin", resolved[0]);
            Assert.AreEqual(@"D:\sdk", resolved[1]);
        }

        [TestMethod]
        public void GetResolvedPathPrepend_RelativePaths_ResolvedAgainstSourceDir()
        {
            var profile = new DirectoryProfile
            {
                Name = "test",
                PathPrepend = new List<string> { @"./bin" },
                SourceDirectory = @"C:\projects\myapp",
            };
            var resolved = profile.GetResolvedPathPrepend();
            Assert.AreEqual(1, resolved.Count);
            Assert.AreEqual(@"C:\projects\myapp\bin", resolved[0]);
        }

        [TestMethod]
        public void JsonDeserialization_ValidJson_Succeeds()
        {
            var json = @"{
                ""name"": ""my-project"",
                ""env"": { ""NODE_ENV"": ""development"" },
                ""path_prepend"": [""./.bin""],
                ""path_append"": [],
                ""scope"": ""shell""
            }";

            var profile = JsonSerializer.Deserialize<DirectoryProfile>(json);
            Assert.IsNotNull(profile);
            Assert.AreEqual("my-project", profile.Name);
            Assert.AreEqual("development", profile.Env["NODE_ENV"]);
            Assert.AreEqual(1, profile.PathPrepend.Count);
            Assert.AreEqual("shell", profile.Scope);
        }

        [TestMethod]
        public void JsonSerialization_RoundTrip_PreservesData()
        {
            var original = new DirectoryProfile
            {
                Name = "test-project",
                Env = new Dictionary<string, string> { { "FOO", "bar" } },
                PathPrepend = new List<string> { "/usr/local/bin" },
                PathAppend = new List<string> { "/opt/tools" },
                Scope = "user",
            };

            var json = JsonSerializer.Serialize(original);
            var deserialized = JsonSerializer.Deserialize<DirectoryProfile>(json);

            Assert.AreEqual(original.Name, deserialized.Name);
            Assert.AreEqual("bar", deserialized.Env["FOO"]);
            Assert.AreEqual(1, deserialized.PathPrepend.Count);
            Assert.AreEqual(1, deserialized.PathAppend.Count);
            Assert.AreEqual("user", deserialized.Scope);
        }

        [TestMethod]
        public void JsonIgnoreProperties_NotSerialized()
        {
            var profile = new DirectoryProfile
            {
                Name = "test",
                SourceDirectory = @"C:\dir",
                SourceFilePath = @"C:\dir\.powertoys-env.json",
                ContentHash = "abc123",
            };

            var json = JsonSerializer.Serialize(profile);
            Assert.IsFalse(json.Contains("SourceDirectory"));
            Assert.IsFalse(json.Contains("SourceFilePath"));
            Assert.IsFalse(json.Contains("ContentHash"));
        }
    }
}
