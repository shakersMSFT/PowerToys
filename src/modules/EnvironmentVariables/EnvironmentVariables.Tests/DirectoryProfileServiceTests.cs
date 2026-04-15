// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text;

using EnvironmentVariablesUILib.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EnvironmentVariables.Tests
{
    [TestClass]
    public class DirectoryProfileServiceTests
    {
        [TestMethod]
        public void ComputeHash_EmptyString_ReturnsValidHash()
        {
            var hash = DirectoryProfileService.ComputeHash(string.Empty);
            Assert.IsNotNull(hash);
            Assert.AreEqual(64, hash.Length); // SHA-256 = 64 hex chars
        }

        [TestMethod]
        public void ComputeHash_SameContent_ReturnsSameHash()
        {
            var hash1 = DirectoryProfileService.ComputeHash("test content");
            var hash2 = DirectoryProfileService.ComputeHash("test content");
            Assert.AreEqual(hash1, hash2);
        }

        [TestMethod]
        public void ComputeHash_DifferentContent_ReturnsDifferentHash()
        {
            var hash1 = DirectoryProfileService.ComputeHash("content A");
            var hash2 = DirectoryProfileService.ComputeHash("content B");
            Assert.AreNotEqual(hash1, hash2);
        }

        [TestMethod]
        public void ComputeHash_ValidJsonContent_ReturnsHexString()
        {
            var json = @"{ ""name"": ""test"", ""env"": {} }";
            var hash = DirectoryProfileService.ComputeHash(json);

            // Should only contain hex characters (uppercase)
            Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(hash, "^[0-9A-F]+$"));
        }

        [TestMethod]
        public void FindConfigFile_NullDirectory_ReturnsNull()
        {
            var service = new DirectoryProfileService();
            Assert.IsNull(service.FindConfigFile(null));
        }

        [TestMethod]
        public void FindConfigFile_EmptyDirectory_ReturnsNull()
        {
            var service = new DirectoryProfileService();
            Assert.IsNull(service.FindConfigFile(string.Empty));
        }

        [TestMethod]
        public void LoadProfile_NonexistentFile_ReturnsNullWithErrors()
        {
            var service = new DirectoryProfileService();
            var profile = service.LoadProfile(@"C:\nonexistent\path\.powertoys-env.json", out var errors);
            Assert.IsNull(profile);
            Assert.IsTrue(errors.Count > 0);
        }

        [TestMethod]
        public void LoadProfile_ValidTempFile_ReturnsProfile()
        {
            var service = new DirectoryProfileService();
            var tempFile = System.IO.Path.GetTempFileName();
            try
            {
                var json = @"{ ""name"": ""test-project"", ""env"": { ""FOO"": ""bar"" }, ""path_prepend"": [], ""scope"": ""shell"" }";
                System.IO.File.WriteAllText(tempFile, json, Encoding.UTF8);

                var profile = service.LoadProfile(tempFile, out var errors);
                Assert.IsNotNull(profile);
                Assert.AreEqual(0, errors.Count);
                Assert.AreEqual("test-project", profile.Name);
                Assert.AreEqual("bar", profile.Env["FOO"]);
                Assert.IsNotNull(profile.ContentHash);
                Assert.IsNotNull(profile.SourceFilePath);
            }
            finally
            {
                System.IO.File.Delete(tempFile);
            }
        }

        [TestMethod]
        public void LoadProfile_InvalidJson_ReturnsNullWithErrors()
        {
            var service = new DirectoryProfileService();
            var tempFile = System.IO.Path.GetTempFileName();
            try
            {
                System.IO.File.WriteAllText(tempFile, "not valid json {{{", Encoding.UTF8);

                var profile = service.LoadProfile(tempFile, out var errors);
                Assert.IsNull(profile);
                Assert.IsTrue(errors.Count > 0);
                Assert.IsTrue(errors[0].Contains("JSON"));
            }
            finally
            {
                System.IO.File.Delete(tempFile);
            }
        }

        [TestMethod]
        public void LoadProfile_MissingName_ReturnsNullWithValidationErrors()
        {
            var service = new DirectoryProfileService();
            var tempFile = System.IO.Path.GetTempFileName();
            try
            {
                var json = @"{ ""env"": { ""FOO"": ""bar"" } }";
                System.IO.File.WriteAllText(tempFile, json, Encoding.UTF8);

                var profile = service.LoadProfile(tempFile, out var errors);
                Assert.IsNull(profile);
                Assert.IsTrue(errors.Count > 0);
                Assert.IsTrue(errors[0].Contains("name"));
            }
            finally
            {
                System.IO.File.Delete(tempFile);
            }
        }

        [TestMethod]
        public void CreateTemplate_CreatesFile()
        {
            var service = new DirectoryProfileService();
            var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.IO.Path.GetRandomFileName());
            System.IO.Directory.CreateDirectory(tempDir);

            try
            {
                var configPath = service.CreateTemplate(tempDir, "my-project");
                Assert.IsTrue(System.IO.File.Exists(configPath));

                var content = System.IO.File.ReadAllText(configPath);
                Assert.IsTrue(content.Contains("my-project"));
            }
            finally
            {
                System.IO.Directory.Delete(tempDir, true);
            }
        }
    }
}
