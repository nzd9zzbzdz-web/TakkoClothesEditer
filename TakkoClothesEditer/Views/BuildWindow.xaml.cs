using TakkoClothesEditer.Controls;
using TakkoClothesEditer.Helpers;
using TakkoClothesEditer.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using static TakkoClothesEditer.Controls.CustomMessageBox;
using static TakkoClothesEditer.Enums;

namespace TakkoClothesEditer.Views
{
    /// <summary>
    /// Interaction logic for BuildWindow.xaml
    /// </summary>
    public partial class BuildWindow : Window, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private string _projectName = MainWindow.AddonManager.ProjectName;
        public string ProjectName
        {
            get => _projectName;
            set
            {
                if (_projectName != value)
                {
                    _projectName = value;
                    OnPropertyChanged(nameof(ProjectName));
                    RefreshBuildState();
                }
            }
        }

        private bool _isBuilding;
        public bool IsBuilding
        {
            get => _isBuilding;
            set
            {
                if (_isBuilding != value)
                {
                    _isBuilding = value;
                    OnPropertyChanged(nameof(IsBuilding));
                }
            }
        }
        private int _progressValue;
        public int ProgressValue
        {
            get => _progressValue;
            set
            {
                if (_progressValue != value)
                {
                    _progressValue = value;
                    OnPropertyChanged(nameof(ProgressValue));
                }
            }
        }

        private bool _splitAddons;
        public bool SplitAddons
        {
            get => _splitAddons;
            set
            {
                if (_splitAddons != value)
                {
                    _splitAddons = value;
                    OnPropertyChanged(nameof(SplitAddons));
                }
            }
        }

        private bool _isWarningVisible;
        public bool IsWarningVisible
        {
            get => _isWarningVisible;
            set
            {
                if (_isWarningVisible != value)
                {
                    _isWarningVisible = value;
                    OnPropertyChanged(nameof(IsWarningVisible));
                }
            }
        }

        private string _warningMessage;
        public string WarningMessage
        {
            get => _warningMessage;
            set
            {
                if (_warningMessage != value)
                {
                    _warningMessage = value;
                    OnPropertyChanged(nameof(WarningMessage));
                }
            }
        }

        private bool _canBuild = true;
        public bool CanBuild
        {
            get => _canBuild;
            set
            {
                if (_canBuild != value)
                {
                    _canBuild = value;
                    OnPropertyChanged(nameof(CanBuild));
                }
            }
        }

        /// <summary>A category of problems, formatted for display in the pre-build report.</summary>
        public sealed record ValidationGroup(string Header, string HeaderBrush, List<string> Lines);

        private BuildValidationReport _validationReport = new([]);

        public bool HasValidationIssues => _validationReport.HasIssues;

        public string ValidationSummary => _validationReport.Summary;

        public List<ValidationGroup> ValidationGroups { get; private set; } = [];

        public string BuildPath { get; set; } = GetDefaultBuildPath();

        /// <summary>
        /// Runs the project checks and reformats them for display.
        /// </summary>
        /// <remarks>
        /// Deliberately does not disable the Build button when problems are found. Some of these
        /// are legitimate - a modeller may know a polygon count is fine - and a tool that refuses
        /// to build teaches people to avoid the check rather than read it. Errors instead require
        /// one explicit confirmation.
        /// </remarks>
        private void RefreshValidationReport()
        {
            _validationReport = BuildValidator.Validate(MainWindow.AddonManager?.Addons);

            ValidationGroups = [.. _validationReport.ByCategory.Select(group =>
            {
                var isError = group.Any(issue => issue.Severity == BuildIssueSeverity.Error);

                // Cap each category: a project with a systemic problem can produce hundreds of
                // identical lines, which buries every other category rather than informing anyone.
                const int maxLinesPerCategory = 8;
                var lines = group
                    .Take(maxLinesPerCategory)
                    .Select(issue => $"{issue.DrawableName} ({issue.AddonName}): {issue.Detail}")
                    .ToList();

                var hidden = group.Count() - lines.Count;
                if (hidden > 0)
                {
                    lines.Add($"...and {hidden} more");
                }

                return new ValidationGroup(
                    $"{group.Key} - {group.Count()}",
                    isError ? "#dc2626" : "#d97706",
                    lines);
            })];

            OnPropertyChanged(nameof(HasValidationIssues));
            OnPropertyChanged(nameof(ValidationSummary));
            OnPropertyChanged(nameof(ValidationGroups));
        }

        /// <summary>
        /// Asks the user to confirm a build that is known to produce a broken resource. Returns
        /// false if they choose to fix the problems first.
        /// </summary>
        private bool ConfirmBuildDespiteErrors()
        {
            if (!_validationReport.HasErrors)
            {
                return true;
            }

            var message =
                $"{_validationReport.ErrorCount} problem(s) will produce a resource that does not work correctly in game.\n\n" +
                "Missing files are skipped, and drawables without textures cannot be selected.\n\n" +
                "Build anyway?";

            var result = CustomMessageBox.Show(
                message,
                "Problems found",
                CustomMessageBoxButtons.YesNo,
                CustomMessageBoxIcon.Warning);

            return result == CustomMessageBoxResult.Yes;
        }

        private static string GetDefaultBuildPath()
        {
            var projectName = MainWindow.AddonManager.ProjectName;
            var mainFolder = PersistentSettingsHelper.Instance.MainProjectsFolder;

            if (string.IsNullOrEmpty(projectName) || string.IsNullOrEmpty(mainFolder))
            {
                return string.Empty;
            }

            return Path.Combine(mainFolder, projectName, "build_output");
        }

        private BuildResourceType _resourceType;

        public BuildWindow()
        {
            InitializeComponent();
            DataContext = this;

            this.Loaded += Window_Loaded;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            split_addons.IsEnabled = MainWindow.AddonManager.Addons.Count > 1;

            RefreshBuildState();
            RefreshValidationReport();
        }

        private void RefreshBuildState()
        {
            var projectNameError = ValidateProjectName();
            if (projectNameError != null)
            {
                IsWarningVisible = true;
                WarningMessage = projectNameError;
                CanBuild = false;
                return;
            }

            if (string.IsNullOrEmpty(BuildPath))
            {
                IsWarningVisible = true;
                WarningMessage = "Build path could not be determined. Please check your project settings.";
                CanBuild = false;
                return;
            }

            var allDrawablesCount = MainWindow.AddonManager.Addons.Sum(a => a.Drawables.Count);
            if (allDrawablesCount == 0)
            {
                IsWarningVisible = true;
                WarningMessage = "No drawables found. Add drawables to be able to build resource.";
                CanBuild = false;
                return;
            }

            IsWarningVisible = false;
            WarningMessage = null;
            CanBuild = true;
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            FocusManager.SetFocusedElement(this, this);
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            e.Cancel = IsBuilding;
        }

        private async Task BuildResource(BuildResourceHelper buildHelper)
        {
            switch (_resourceType)
            {
                case BuildResourceType.FiveM:
                    await buildHelper.BuildFiveMResource();
                    break;
                case BuildResourceType.AltV:
                    await buildHelper.BuildAltVResource();
                    break;
                case BuildResourceType.Singleplayer:
                    await buildHelper.BuildSingleplayerResource();
                    break;
                default:
                    throw new NotImplementedException($"Unsupported resource type: {_resourceType}");
            }
        }

        private async void build_MyBtnClickEvent(object sender, RoutedEventArgs e)
        {
            RefreshBuildState();
            if (!CanBuild)
            {
                return;
            }

            if (string.IsNullOrEmpty(ProjectName) || string.IsNullOrEmpty(BuildPath))
            {
                CustomMessageBox.Show("Please fill in all fields. Make sure a project is loaded.", "Error", CustomMessageBoxButtons.OKOnly);
                return;
            }

            // Re-checked here rather than trusting the report from when the window opened: files
            // can be moved or deleted while it is sitting there.
            RefreshValidationReport();
            if (!ConfirmBuildDespiteErrors())
            {
                return;
            }

            var buildButton = sender as CustomButton;
            if (buildButton != null)
            {
                buildButton.IsEnabled = false; // blocking interactions - spamming button led to building multiple times/exception
            }

            int totalSteps = MainWindow.AddonManager.GetTotalDrawableAndTextureCount();

            ProgressValue = 0;
            pbBuild.Maximum = totalSteps;
            IsBuilding = true;

            await SaveHelper.SaveAsync();

            try
            {
                var timer = new Stopwatch();

                timer.Start();

                var progress = new Progress<int>(value => ProgressValue += value);
                var buildHelper = new BuildResourceHelper(ProjectName, BuildPath, progress, _resourceType, SplitAddons);

                await Task.Run(() => BuildResource(buildHelper)); // moved out of ui thread, so users don't think tool stopped responding

                timer.Stop();

                WriteInstallInstructions();

                var installSummary = InstallInstructions.GetSummary(_resourceType, ProjectName);
                var message =
                    $"Build done, elapsed time: {timer.Elapsed}\n\n" +
                    $"{installSummary}\n\n" +
                    $"Full instructions are saved as {InstallInstructions.FileName} in the build folder.";

                CustomMessageBox.Show(message, "Build done", CustomMessageBoxButtons.OpenFolder, BuildPath);
                LogHelper.Log($"Build done, elapsed time: {timer.Elapsed}");
            }
            catch (Exception ex)
            {
                LogHelper.Log($"Build failed: {ex}", LogType.Error);
                CustomMessageBox.Show($"Build failed:\n\n{ex}", "Error", CustomMessageBoxButtons.OKOnly, CustomMessageBoxIcon.Error);
            }
            finally
            {
                ProgressValue = totalSteps; // make sure that progress bar is full

                if (buildButton != null)
                {
                    buildButton.IsEnabled = true;
                }

                IsBuilding = false;
                Close();
            }
        }

        /// <summary>
        /// Drops the install instructions into the build output.
        /// </summary>
        /// <remarks>
        /// The dialog that shows the same steps is transient, and people come back to a build
        /// folder days later. Failing to write it must never fail the build - the resource itself
        /// is already complete by this point.
        /// </remarks>
        private void WriteInstallInstructions()
        {
            try
            {
                var text = InstallInstructions.GetFullText(
                    _resourceType,
                    ProjectName,
                    SplitAddons,
                    MainWindow.AddonManager?.Addons?.Count ?? 1);

                Directory.CreateDirectory(BuildPath);
                File.WriteAllText(Path.Combine(BuildPath, InstallInstructions.FileName), text);
            }
            catch (Exception ex)
            {
                LogHelper.Log($"Could not write {InstallInstructions.FileName}: {ex.Message}", LogType.Warning);
            }
        }

        private void RadioButton_ChangedEvent(object sender, RoutedEventArgs e)
        {
            if (sender is ModernLabelRadioButton radioButton && radioButton.IsChecked == true)
            {
                _resourceType = radioButton.Label switch
                {
                    "FiveM" => BuildResourceType.FiveM,
                    "AltV" => BuildResourceType.AltV,
                    "Singleplayer" => BuildResourceType.Singleplayer,
                    _ => throw new NotImplementedException()
                };


                // Singleplayer doesn't support splitting addons
                if (_resourceType == BuildResourceType.Singleplayer)
                {
                    SplitAddons = false;
                    split_addons.IsEnabled = false;
                }
                else if (DataContext != null) // check if DataContext exist, to prevent error (happens on initialization)
                {
                    split_addons.IsEnabled = MainWindow.AddonManager.Addons.Count > 1;
                }
            }
        }

        // Shared with the create/open dialog so the two cannot drift apart again - a name accepted
        // when the project was created has to still be buildable an hour later.
        private string ValidateProjectName() => ProjectNameValidator.Validate(ProjectName);
    }
}
