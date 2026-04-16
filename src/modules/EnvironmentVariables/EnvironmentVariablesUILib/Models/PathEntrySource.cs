// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace EnvironmentVariablesUILib.Models
{
    public enum PathEntrySourceType
    {
        System,
        User,
        Profile,
        DirectoryProfile,
        Installer,
        Unknown,
    }

    public class PathEntrySource
    {
        public PathEntrySourceType SourceType { get; set; }

        /// <summary>
        /// Gets or sets the display label for the source (e.g., profile name, installer name).
        /// </summary>
        public string SourceLabel { get; set; }

        /// <summary>
        /// Gets or sets the detected tool name if this PATH entry matches a known version manager pattern (e.g., "Python", "Node").
        /// </summary>
        public string DetectedTool { get; set; }

        /// <summary>
        /// Gets or sets the detected version string (e.g., "3.12.0", "20.11.0").
        /// </summary>
        public string DetectedVersion { get; set; }

        /// <summary>
        /// Gets or sets the detected version manager name (e.g., "pyenv", "nvm", "scoop").
        /// </summary>
        public string DetectedManager { get; set; }

        public bool HasToolInfo => !string.IsNullOrEmpty(DetectedTool);

        public string ToolDisplayLabel
        {
            get
            {
                if (!HasToolInfo)
                {
                    return null;
                }

                var label = $"{DetectedTool} {DetectedVersion}";
                if (!string.IsNullOrEmpty(DetectedManager))
                {
                    label += $" via {DetectedManager}";
                }

                return label;
            }
        }

        public PathEntrySource()
        {
            SourceType = PathEntrySourceType.Unknown;
        }

        public PathEntrySource(PathEntrySourceType sourceType, string sourceLabel = null)
        {
            SourceType = sourceType;
            SourceLabel = sourceLabel;
        }
    }
}
