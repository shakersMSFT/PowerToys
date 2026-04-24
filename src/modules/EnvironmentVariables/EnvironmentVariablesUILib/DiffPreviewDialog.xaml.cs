// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using EnvironmentVariablesUILib.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace EnvironmentVariablesUILib
{
    public sealed partial class DiffPreviewDialog : ContentDialog
    {
        public DiffViewModel ViewModel { get; }

        public DiffPreviewDialog()
        {
            ViewModel = new DiffViewModel();
            this.InitializeComponent();
        }

        public DiffPreviewDialog(DiffViewModel viewModel)
        {
            ViewModel = viewModel;
            this.InitializeComponent();
        }
    }
}
