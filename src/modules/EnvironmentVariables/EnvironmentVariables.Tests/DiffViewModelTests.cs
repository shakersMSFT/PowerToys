// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;

using EnvironmentVariablesUILib.Models;
using EnvironmentVariablesUILib.ViewModels;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EnvironmentVariables.Tests
{
    [TestClass]
    public class DiffViewModelTests
    {
        [TestMethod]
        public void ComputeDiff_EmptyProfile_NoChanges()
        {
            var vm = new DiffViewModel();
            var profile = new ProfileVariablesSet(Guid.NewGuid(), "empty-profile");
            var current = new List<Variable>();

            vm.ComputeDiff(profile, current);

            Assert.IsFalse(vm.HasChanges);
            Assert.AreEqual(0, vm.Entries.Count);
        }

        [TestMethod]
        public void ComputeDiff_AddedVariable_ShowsAdded()
        {
            var vm = new DiffViewModel();
            var profile = new ProfileVariablesSet(Guid.NewGuid(), "test-profile");
            profile.Variables.Add(new Variable("NEW_VAR", "value", VariablesSetType.Profile));

            var current = new List<Variable>();

            vm.ComputeDiff(profile, current);

            Assert.IsTrue(vm.HasChanges);
            Assert.AreEqual(1, vm.Entries.Count);
            Assert.AreEqual(DiffChangeType.Added, vm.Entries[0].ChangeType);
            Assert.AreEqual("NEW_VAR", vm.Entries[0].VariableName);
            Assert.AreEqual("value", vm.Entries[0].ProposedValue);
            Assert.IsNull(vm.Entries[0].CurrentValue);
        }

        [TestMethod]
        public void ComputeDiff_ModifiedVariable_ShowsModified()
        {
            var vm = new DiffViewModel();
            var profile = new ProfileVariablesSet(Guid.NewGuid(), "test-profile");
            profile.Variables.Add(new Variable("EXISTING", "new_value", VariablesSetType.Profile));

            var current = new List<Variable>
            {
                new Variable("EXISTING", "old_value", VariablesSetType.User),
            };

            vm.ComputeDiff(profile, current);

            Assert.IsTrue(vm.HasChanges);
            Assert.AreEqual(1, vm.Entries.Count);
            Assert.AreEqual(DiffChangeType.Modified, vm.Entries[0].ChangeType);
            Assert.AreEqual("old_value", vm.Entries[0].CurrentValue);
            Assert.AreEqual("new_value", vm.Entries[0].ProposedValue);
        }

        [TestMethod]
        public void ComputeDiff_UnchangedVariable_ExcludedFromEntries()
        {
            var vm = new DiffViewModel();
            var profile = new ProfileVariablesSet(Guid.NewGuid(), "test-profile");
            profile.Variables.Add(new Variable("SAME", "value", VariablesSetType.Profile));

            var current = new List<Variable>
            {
                new Variable("SAME", "value", VariablesSetType.User),
            };

            vm.ComputeDiff(profile, current);

            Assert.IsFalse(vm.HasChanges);
            Assert.AreEqual(0, vm.Entries.Count);
        }

        [TestMethod]
        public void ComputeDiff_MixedChanges_SummarizedCorrectly()
        {
            var vm = new DiffViewModel();
            var profile = new ProfileVariablesSet(Guid.NewGuid(), "test-profile");
            profile.Variables.Add(new Variable("NEW1", "val", VariablesSetType.Profile));
            profile.Variables.Add(new Variable("NEW2", "val", VariablesSetType.Profile));
            profile.Variables.Add(new Variable("CHANGED", "new", VariablesSetType.Profile));

            var current = new List<Variable>
            {
                new Variable("CHANGED", "old", VariablesSetType.User),
            };

            vm.ComputeDiff(profile, current);

            Assert.IsTrue(vm.HasChanges);
            Assert.AreEqual(3, vm.Entries.Count);
            Assert.IsTrue(vm.SummaryText.Contains("2 added"));
            Assert.IsTrue(vm.SummaryText.Contains("1 modified"));
        }

        [TestMethod]
        public void ComputeDiff_SetsProfileName()
        {
            var vm = new DiffViewModel();
            var profile = new ProfileVariablesSet(Guid.NewGuid(), "my-profile");
            vm.ComputeDiff(profile, new List<Variable>());
            Assert.AreEqual("my-profile", vm.ProfileName);
        }

        [TestMethod]
        public void SummaryText_NoChanges_ReturnsNoChanges()
        {
            var vm = new DiffViewModel();
            Assert.AreEqual("No changes to apply.", vm.SummaryText);
        }

        [TestMethod]
        public void DiffEntry_ChangeTypeDisplay_Added()
        {
            var entry = new DiffEntry { ChangeType = DiffChangeType.Added };
            Assert.AreEqual("+", entry.ChangeTypeDisplay);
        }

        [TestMethod]
        public void DiffEntry_ChangeTypeDisplay_Modified()
        {
            var entry = new DiffEntry { ChangeType = DiffChangeType.Modified };
            Assert.AreEqual("~", entry.ChangeTypeDisplay);
        }

        [TestMethod]
        public void DiffEntry_ChangeTypeDisplay_Removed()
        {
            var entry = new DiffEntry { ChangeType = DiffChangeType.Removed };
            Assert.AreEqual("-", entry.ChangeTypeDisplay);
        }

        [TestMethod]
        public void DiffEntry_ChangeTypeDisplay_Unchanged()
        {
            var entry = new DiffEntry { ChangeType = DiffChangeType.Unchanged };
            Assert.AreEqual("=", entry.ChangeTypeDisplay);
        }
    }
}
