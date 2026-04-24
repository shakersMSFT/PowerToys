// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using EnvironmentVariablesUILib.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EnvironmentVariables.Tests
{
    [TestClass]
    public class PathEntrySourceTests
    {
        [TestMethod]
        public void DefaultConstructor_SetsUnknownType()
        {
            var source = new PathEntrySource();
            Assert.AreEqual(PathEntrySourceType.Unknown, source.SourceType);
        }

        [TestMethod]
        public void ParameterizedConstructor_SetsProperties()
        {
            var source = new PathEntrySource(PathEntrySourceType.User, "User PATH");
            Assert.AreEqual(PathEntrySourceType.User, source.SourceType);
            Assert.AreEqual("User PATH", source.SourceLabel);
        }

        [TestMethod]
        public void HasToolInfo_NoTool_ReturnsFalse()
        {
            var source = new PathEntrySource();
            Assert.IsFalse(source.HasToolInfo);
        }

        [TestMethod]
        public void HasToolInfo_WithTool_ReturnsTrue()
        {
            var source = new PathEntrySource
            {
                DetectedTool = "Python",
            };
            Assert.IsTrue(source.HasToolInfo);
        }

        [TestMethod]
        public void ToolDisplayLabel_NoToolInfo_ReturnsNull()
        {
            var source = new PathEntrySource();
            Assert.IsNull(source.ToolDisplayLabel);
        }

        [TestMethod]
        public void ToolDisplayLabel_ToolAndVersion_FormatsCorrectly()
        {
            var source = new PathEntrySource
            {
                DetectedTool = "Python",
                DetectedVersion = "3.12.0",
            };
            Assert.AreEqual("Python 3.12.0", source.ToolDisplayLabel);
        }

        [TestMethod]
        public void ToolDisplayLabel_ToolVersionAndManager_FormatsCorrectly()
        {
            var source = new PathEntrySource
            {
                DetectedTool = "Python",
                DetectedVersion = "3.12.0",
                DetectedManager = "pyenv",
            };
            Assert.AreEqual("Python 3.12.0 via pyenv", source.ToolDisplayLabel);
        }

        [TestMethod]
        public void ToolDisplayLabel_ToolAndNullVersion_FormatsCorrectly()
        {
            var source = new PathEntrySource
            {
                DetectedTool = ".NET",
                DetectedVersion = null,
            };
            Assert.AreEqual(".NET ", source.ToolDisplayLabel);
        }
    }
}
