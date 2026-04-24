// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using EnvironmentVariablesUILib.Helpers;
using EnvironmentVariablesUILib.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EnvironmentVariables.Tests
{
    [TestClass]
    public class ToolVersionDetectorTests
    {
        [TestInitialize]
        public void Setup()
        {
            ToolVersionDetector.ClearCache();
        }

        [TestMethod]
        public void DetectTool_NullInput_ReturnsNull()
        {
            Assert.IsNull(ToolVersionDetector.DetectTool(null));
        }

        [TestMethod]
        public void DetectTool_EmptyInput_ReturnsNull()
        {
            Assert.IsNull(ToolVersionDetector.DetectTool(string.Empty));
        }

        [TestMethod]
        public void DetectTool_WhitespaceInput_ReturnsNull()
        {
            Assert.IsNull(ToolVersionDetector.DetectTool("   "));
        }

        [TestMethod]
        public void DetectTool_UnrecognizedPath_ReturnsNull()
        {
            Assert.IsNull(ToolVersionDetector.DetectTool(@"C:\Windows\System32"));
        }

        [TestMethod]
        [DataRow(@"C:\Users\dev\AppData\Roaming\nvm\v20.11.0", "Node", "20.11.0", "nvm")]
        [DataRow(@"C:\Users\dev\AppData\Roaming\nvm\20.11.0", "Node", "20.11.0", "nvm")]
        [DataRow(@"C:\nvm\v18.0.0", "Node", "18.0.0", "nvm")]
        public void DetectTool_NvmPaths_DetectsNode(string path, string expectedTool, string expectedVersion, string expectedManager)
        {
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual(expectedTool, result.DetectedTool);
            Assert.AreEqual(expectedVersion, result.DetectedVersion);
            Assert.AreEqual(expectedManager, result.DetectedManager);
        }

        [TestMethod]
        [DataRow(@"C:\Users\dev\.pyenv\versions\3.12.0\Scripts", "Python", "3.12.0", "pyenv")]
        [DataRow(@"C:\Users\dev\.pyenv\pyenv-win\versions\3.11.5", "Python", "3.11.5", "pyenv")]
        [DataRow(@"C:\Users\dev\.pyenv\versions\3.10.0", "Python", "3.10.0", "pyenv")]
        public void DetectTool_PyenvPaths_DetectsPython(string path, string expectedTool, string expectedVersion, string expectedManager)
        {
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual(expectedTool, result.DetectedTool);
            Assert.AreEqual(expectedVersion, result.DetectedVersion);
            Assert.AreEqual(expectedManager, result.DetectedManager);
        }

        [TestMethod]
        [DataRow(@"C:\Users\dev\scoop\apps\python\3.12.0", "Python", "3.12.0", "scoop")]
        [DataRow(@"C:\Users\dev\scoop\apps\nodejs\20.11.0", "Node", "20.11.0", "scoop")]
        [DataRow(@"C:\Users\dev\scoop\apps\go\1.22.0", "Go", "1.22.0", "scoop")]
        [DataRow(@"C:\Users\dev\scoop\apps\ruby\3.2.0", "Ruby", "3.2.0", "scoop")]
        public void DetectTool_ScoopPaths_DetectsTools(string path, string expectedTool, string expectedVersion, string expectedManager)
        {
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual(expectedTool, result.DetectedTool);
            Assert.AreEqual(expectedVersion, result.DetectedVersion);
            Assert.AreEqual(expectedManager, result.DetectedManager);
        }

        [TestMethod]
        [DataRow(@"C:\Users\dev\scoop\apps\java\openjdk-21.0.1", "Java", "scoop")]
        [DataRow(@"C:\Users\dev\scoop\apps\rustup\current", "Rust", "scoop")]
        public void DetectTool_ScoopSpecialPaths_DetectsTools(string path, string expectedTool, string expectedManager)
        {
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual(expectedTool, result.DetectedTool);
            Assert.AreEqual(expectedManager, result.DetectedManager);
        }

        [TestMethod]
        public void DetectTool_CargoPath_DetectsRust()
        {
            var result = ToolVersionDetector.DetectTool(@"C:\Users\dev\.cargo\bin");
            Assert.IsNotNull(result);
            Assert.AreEqual("Rust", result.DetectedTool);
            Assert.AreEqual("rustup", result.DetectedManager);
        }

        [TestMethod]
        [DataRow(@"C:\Users\dev\go\1.22.0\bin", "Go", "1.22.0")]
        [DataRow(@"C:\Go\bin", "Go", null)]
        public void DetectTool_GoPaths_DetectsGo(string path, string expectedTool, string expectedVersion)
        {
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual(expectedTool, result.DetectedTool);
            Assert.AreEqual(expectedVersion, result.DetectedVersion);
            Assert.IsNull(result.DetectedManager);
        }

        [TestMethod]
        [DataRow(@"C:\Users\dev\.rubies\3.2.0\bin", "Ruby", "3.2.0", "rbenv")]
        [DataRow(@"C:\Ruby30-x64\bin", "Ruby", "30", null)]
        public void DetectTool_RubyPaths_DetectsRuby(string path, string expectedTool, string expectedVersion, string expectedManager)
        {
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual(expectedTool, result.DetectedTool);
            Assert.AreEqual(expectedVersion, result.DetectedVersion);
            Assert.AreEqual(expectedManager, result.DetectedManager);
        }

        [TestMethod]
        public void DetectTool_JuliaupPath_DetectsJulia()
        {
            var result = ToolVersionDetector.DetectTool(@"C:\Users\dev\.julia\juliaup\julia-1.10.0+0.x64.w64.mingw32\bin");
            Assert.IsNotNull(result);
            Assert.AreEqual("Julia", result.DetectedTool);
            Assert.AreEqual("1.10.0", result.DetectedVersion);
            Assert.AreEqual("juliaup", result.DetectedManager);
        }

        [TestMethod]
        [DataRow(@"C:\Python312\", "Python", "3.12")]
        [DataRow(@"C:\Python311\Scripts", "Python", "3.11")]
        public void DetectTool_PythonStandardPaths_DetectsPython(string path, string expectedTool, string expectedVersion)
        {
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual(expectedTool, result.DetectedTool);
            Assert.AreEqual(expectedVersion, result.DetectedVersion);
        }

        [TestMethod]
        [DataRow(@"C:\Program Files\Java\jdk-21.0.1\bin", "Java", "21.0.1")]
        [DataRow(@"C:\Program Files\Java\jdk1.8.0_391\bin", "Java", "1.8.0")]
        public void DetectTool_JavaPaths_DetectsJava(string path, string expectedTool, string expectedVersion)
        {
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual(expectedTool, result.DetectedTool);
            Assert.AreEqual(expectedVersion, result.DetectedVersion);
        }

        [TestMethod]
        public void DetectTool_DotnetPath_DetectsDotnet()
        {
            var result = ToolVersionDetector.DetectTool(@"C:\Program Files\dotnet");
            Assert.IsNotNull(result);
            Assert.AreEqual(".NET", result.DetectedTool);
        }

        [TestMethod]
        public void DetectTool_NodejsPath_DetectsNode()
        {
            var result = ToolVersionDetector.DetectTool(@"C:\Program Files\nodejs");
            Assert.IsNotNull(result);
            Assert.AreEqual("Node", result.DetectedTool);
        }

        [TestMethod]
        public void DetectTool_CachesResults()
        {
            var path = @"C:\Users\dev\AppData\Roaming\nvm\v20.11.0";
            var result1 = ToolVersionDetector.DetectTool(path);
            var result2 = ToolVersionDetector.DetectTool(path);

            Assert.IsNotNull(result1);
            Assert.IsNotNull(result2);
            Assert.AreEqual(result1.DetectedTool, result2.DetectedTool);
            Assert.AreEqual(result1.DetectedVersion, result2.DetectedVersion);
        }

        [TestMethod]
        public void DetectTool_CachesNullResults()
        {
            var path = @"C:\Windows\System32";
            var result1 = ToolVersionDetector.DetectTool(path);
            var result2 = ToolVersionDetector.DetectTool(path);

            Assert.IsNull(result1);
            Assert.IsNull(result2);
        }

        [TestMethod]
        public void ClearCache_AllowsRedetection()
        {
            var path = @"C:\Users\dev\AppData\Roaming\nvm\v20.11.0";
            ToolVersionDetector.DetectTool(path);
            ToolVersionDetector.ClearCache();

            // Should still detect after cache cleared
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual("Node", result.DetectedTool);
        }

        [TestMethod]
        public void EnrichWithToolInfo_EnrichesExistingSource()
        {
            var source = new PathEntrySource(PathEntrySourceType.User, "User PATH");
            ToolVersionDetector.EnrichWithToolInfo(source, @"C:\Users\dev\AppData\Roaming\nvm\v20.11.0");

            Assert.AreEqual("Node", source.DetectedTool);
            Assert.AreEqual("20.11.0", source.DetectedVersion);
            Assert.AreEqual("nvm", source.DetectedManager);
            Assert.AreEqual(PathEntrySourceType.User, source.SourceType);
            Assert.AreEqual("User PATH", source.SourceLabel);
        }

        [TestMethod]
        public void EnrichWithToolInfo_UnrecognizedPath_DoesNotModify()
        {
            var source = new PathEntrySource(PathEntrySourceType.System, "System PATH");
            ToolVersionDetector.EnrichWithToolInfo(source, @"C:\Windows\System32");

            Assert.IsNull(source.DetectedTool);
            Assert.IsNull(source.DetectedVersion);
            Assert.IsNull(source.DetectedManager);
        }

        [TestMethod]
        [DataRow(@"c:\users\dev\appdata\roaming\nvm\v20.11.0")]
        [DataRow(@"C:\USERS\DEV\APPDATA\ROAMING\NVM\V20.11.0")]
        public void DetectTool_CaseInsensitive(string path)
        {
            var result = ToolVersionDetector.DetectTool(path);
            Assert.IsNotNull(result);
            Assert.AreEqual("Node", result.DetectedTool);
        }
    }
}
