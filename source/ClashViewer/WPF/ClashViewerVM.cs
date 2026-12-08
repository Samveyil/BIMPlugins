using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMPlugins.ClashViewer.Classes;
using BIMPlugins.ExtStorage;
using BIMPlugins.ExtStorage.Comparers;
using BIMPlugins.ExtStorage.Extensions;
using BIMPlugins.ExtStorage.Extensions.UtilsExtensions;
using BIMPlugins.Localization;
using BIMPlugins.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Xml.Linq;

namespace BIMPlugins.ClashViewer.WPF
{
    public partial class ClashViewerVM : ObservableObject
    {
        [ObservableProperty] private string _xmlFilePath;
        [ObservableProperty] private string _reportDate;
        [ObservableProperty] private string _syncTime;
        [ObservableProperty] private bool _isWorkFile = false;

        [ObservableProperty] private ObservableCollection<string> _levels = [];
        [ObservableProperty] private ObservableCollection<string> _sections = [];
        [ObservableProperty] private ObservableCollection<string> _familyNames = [];
        [ObservableProperty] private string _selectedStatusToFilter;
        [ObservableProperty] private string _selectedLevelToFilter;
        [ObservableProperty] private string _selectedSectionToFilter;
        [ObservableProperty] private string _selectedFamilyNameToFilter;
        [ObservableProperty] private string _selectedUserFilterRules;
        [ObservableProperty] private bool _containsBothElements = false;

        [ObservableProperty] private string _clashTestFilter;
        [ObservableProperty][NotifyCanExecuteChangedFor(nameof(SyncCommand))] private ClashTest _selectedClashTest;
        [ObservableProperty] private ClashResult _selectedClashResult;
        [ObservableProperty] private ObservableCollection<ClashResult> _selectedClashResults = [];
        
        [ObservableProperty] private double _progressStatus = 0;
        [ObservableProperty] private double _padding = 2000;
        [ObservableProperty] private bool _isolateElements = false;
        
        [ObservableProperty] private string _leftSection;
        [ObservableProperty] private string _rightSection;
        [ObservableProperty] private bool _isLeftEqualRight;
        [ObservableProperty][NotifyCanExecuteChangedFor(nameof(WriteNewCommentCommand))] private string _newCommentText;

        private UserFilterVM _userFilterVM;
        private XDocument _xDoc;
        private string _xmlDirectory;
        private string _syncXDocPath;
        private readonly ObservableCollection<ClashTest> _clashTests = [];
        private readonly string _username = RevitAPI.Application.Username;

        // A report with a date in its name is an archived copy: its history is read, never written.
        private static readonly Regex DatedReportName = new(@"\d{6}|\d{8}");

        // How long to wait for the history file while another user has it open.
        private static readonly TimeSpan HistoryLockTimeout = TimeSpan.FromSeconds(5);

        partial void OnXmlFilePathChanged(string value)
        {
            SyncTime = null;
            SelectedClashTest = null;
            _userFilterVM = null;
            SelectedUserFilterRules = null;
            _clashTests.Clear();

            if (value == null)
            {
                ReportDate = null;
                return;
            }

            _xmlDirectory = Path.GetDirectoryName(value);
            ReportDate = File.GetLastWriteTime(value).ToString("dd-MM-yyyy H:mm");

            var commentDirPath = _xmlDirectory.AppendPath(ClashData.CommentsFolder);
            _syncXDocPath = commentDirPath.AppendPath("SEPluginsJournal.xml");

            if (IsWorkFile)
            {
                Directory.CreateDirectory(commentDirPath);
                Directory.CreateDirectory(commentDirPath.AppendPath(ClashData.ArchiveFolder));

                if (!File.Exists(_syncXDocPath))
                {
                    var xDoc = new XDocument(new XElement("clashTests"));
                    xDoc.Save(_syncXDocPath);
                }

                ArchiveHistory();
            }

            LoadClashTests();
        }

        partial void OnSelectedStatusToFilterChanged(string value)
        {
            RefreshClashResults();
        }
        partial void OnSelectedLevelToFilterChanged(string value)
        {
            RefreshClashResults();
        }
        partial void OnSelectedSectionToFilterChanged(string value)
        {
            RefreshClashResults();
        }
        partial void OnSelectedFamilyNameToFilterChanged(string value)
        {
            RefreshClashResults();
        }
        partial void OnContainsBothElementsChanged(bool value)
        {
            RefreshClashResults();
        }

        partial void OnClashTestFilterChanged(string value)
        {
            FilteredClashTests.Refresh();
        }
        partial void OnSelectedClashTestChanged(ClashTest value)
        {
            if (value == null)
            {
                ProgressStatus = 0;
                return;
            }

            if (value.ClashResults.Count == 0)
            {
                GetClashResults(value);
            }

            // The test "AR - KR_walls" gives the two sections responsible for its clashes: "AR" and "KR".
            var sections = value.Name.Split('-').Select(n => n.Split('_')[0].Split('(')[0].Trim()).ToList();
            LeftSection = sections[0];
            RightSection = sections.Count > 1 ? sections[1] : sections[0];
            IsLeftEqualRight = LeftSection == RightSection;

            GetClashHistories(value);
            GetOldTypeClashHistories(value);
            SetActiveClashesPercent();

            Levels = new(value.ClashResults
                .Select(cl => cl.LevelName)
                .ToHashSet()
                .OrderBy(l => l, new NaturalComparer()));

            Sections = new(new List<string>() { LeftSection, RightSection }.OrderBy(p => p));

            FamilyNames = new(value.ClashResults.SelectMany(c => c.ClashObjects)
                .Select(cl => cl.FamilyName)
                .ToHashSet()
                .OrderBy(l => l, new NaturalComparer()));

            _userFilterVM = null;

            RefreshClashResults();
        }

        public List<string> Statuses { get; } = [ClashData.StatusActive, ClashData.StatusFixed, ClashData.StatusNotClash];
        public ICollectionView FilteredClashTests { get; }

        private ExternalEvent ExEvent { get; }

        public ClashViewerVM()
        {
            ExEvent = RevitAPI.CreateExtEvent(this, vm => vm.SetSectionBox());

            FilteredClashTests = CollectionViewSource.GetDefaultView(_clashTests);

            FilteredClashTests.Filter = item =>
            {
                if (ClashTestFilter.IsNullOrEmpty())
                    return true;

                var clashTest = (ClashTest)item;
                return clashTest.Name.Contains(ClashTestFilter);
            };
        }

        [RelayCommand]
        private void SelectXMLFile()
        {
            var dialog = new OpenFileDialog();
            dialog.DefaultExt = "*.xml";
            dialog.Title = Strings.Clash_SelectReport;
            dialog.Filter = Strings.Clash_ReportFilter;

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    _xDoc = XDocument.Load(dialog.FileName);

                    IsWorkFile = !DatedReportName.IsMatch(dialog.SafeFileName);

                    XmlFilePath = null;
                    XmlFilePath = dialog.FileName;
                }
                catch
                {
                    MessageDialog.Show(Strings.Clash_ReportIncomplete, icon: MessageIcon.Error);
                    XmlFilePath = null;
                }
            }
        }

        [RelayCommand(CanExecute = (nameof(IsUIDocumentActive)))]
        private void UserFilter()
        {
            if (_userFilterVM == null)
            {
                var doc = RevitAPI.Document;

                var ids = SelectedClashTest.ClashResults.SelectMany(c => c.ClashObjects)
                    .Select(cl => cl.Id)
                    .ToHashSet()
                    .ToList();

                var elements = new List<Element>();
                foreach (var id in ids)
                {
                    var element = new ElementId(id).ToElement(doc);
                    if (element == null || element.Category == null) continue;

                    elements.Add(element);
                }

                if (elements.Count == 0)
                {
                    MessageDialog.Show(Strings.Clash_NoTestElements, icon: MessageIcon.Warning);
                    return;
                }

                _userFilterVM = new UserFilterVM(elements);
            }

            new UserFilterWindow(_userFilterVM).ShowDialog();

            if (_userFilterVM.IsCommandExecuted)
            {
                SelectedUserFilterRules = _userFilterVM.SelectedFilterRules;
                RefreshClashResults();
            }
            else
            {
                _userFilterVM = null;
            }
        }

        [RelayCommand]
        private void ClearUserFilter()
        {
            _userFilterVM = null;
            SelectedUserFilterRules = null;
            RefreshClashResults();
        }

        [RelayCommand]
        private void ClearFilter(string filter)
        {
            switch (filter)
            {
                case "Status": SelectedStatusToFilter = null; break;
                case "Level": SelectedLevelToFilter = null; break;
                case "Section": SelectedSectionToFilter = null; break;
                case "FamilyName": SelectedFamilyNameToFilter = null; break;
            }
        }

        [RelayCommand]
        private void SetStatus(string status)
        {
            foreach (var clashResult in SelectedClashResults)
            {
                ApplyStatus(clashResult, status);
            }

            SetActiveClashesPercent();
            RefreshClashResults();
        }

        // Clicking the status that the own unsynchronized change replaced undoes that change instead of adding one more.
        private void ApplyStatus(ClashResult clashResult, string status)
        {
            var historyItem = clashResult.HistoryItems.FirstOrDefault();
            var oldStatus = historyItem != null && historyItem.Author == _username ? historyItem.OldStatus : string.Empty;

            if (oldStatus == status)
            {
                clashResult.HistoryItems.Remove(historyItem);
                clashResult.IsModified = false;
            }
            else
            {
                clashResult.HistoryItems.Insert(0, new HistoryItem(clashResult.Status, status) { Author = _username });
                clashResult.IsModified = true;
            }

            clashResult.Status = status;
        }

        // The share of the clashes no longer active; 0 and 100 only when none or all of them are done.
        private void SetActiveClashesPercent()
        {
            var clashResults = SelectedClashTest.ClashResults;
            var percent = 100.0 * clashResults.Count(c => !c.IsActive) / clashResults.Count;

            ProgressStatus = percent > 0 && percent < 1 ? 1
                : percent > 99 && percent < 100 ? 99
                : Math.Round(percent);
        }

        [RelayCommand]
        private void AssignRole(string role)
        {
            foreach (var clashResult in SelectedClashResults)
            {
                var oldRole = string.Empty;
                var historyItem = clashResult.HistoryItems.FirstOrDefault();
                if (historyItem != null && historyItem.Author == _username)
                {
                    oldRole = historyItem.OldRole;
                    if (oldRole == role || oldRole == string.Empty)
                    {
                        clashResult.HistoryItems.Remove(historyItem);
                        clashResult.IsModified = false;
                    }
                }

                if (oldRole != role)
                {
                    clashResult.HistoryItems.Insert(
                        0,
                        new HistoryItem($"{ClashData.HistoryRole} {ClashData.Department} {role}") { Author = _username, OldRole = clashResult.AssignedTo ?? string.Empty }
                    );
                    clashResult.IsModified = true;
                }

                if (clashResult.HistoryItems.FirstOrDefault(h => h.Comment.StartsWith(ClashData.HistoryRole)) == null)
                {
                    clashResult.AssignedTo = null;
                    clashResult.IsLeftSelected = null;
                }    
                else
                {
                    clashResult.AssignedTo = role;
                    clashResult.IsLeftSelected = LeftSection == role;
                }
            }

            RefreshClashResults();
        }

        [RelayCommand(CanExecute = nameof(IsWriteCommentEnabled))]
        private void WriteNewComment()
        {
            // One answer to the question is used for all the selected clashes.
            bool? answer = null;
            bool Ask(string question) =>
                (answer ??= MessageDialog.Show(question, buttons: MessageButtons.YesNo, icon: MessageIcon.Question) == MessageResult.Yes) == true;

            foreach (var clashResult in SelectedClashResults)
            {
                // Only an own change not synchronized yet can still be edited.
                var historyItem = clashResult.HistoryItems.FirstOrDefault();
                var isOwnChange = historyItem != null && historyItem.Author == _username && clashResult.IsModified;

                if (isOwnChange && IsComment(historyItem) && DateTime.Now - historyItem.Time <= TimeSpan.FromMinutes(3) && Ask(Strings.Clash_OverwriteComment))
                {
                    historyItem.Comment = NewCommentText;
                }
                else if (isOwnChange && historyItem.Comment.StartsWith(ClashData.HistoryRole) && Ask(Strings.Clash_CommentToRole))
                {
                    historyItem.Comment = historyItem.Comment.Split('\n')[0] + "\n" + NewCommentText;
                }
                else
                {
                    clashResult.HistoryItems.Insert(0, new HistoryItem(NewCommentText) { Author = _username });
                }

                clashResult.LastComment = NewCommentText;
                clashResult.IsModified = true;
            }

            NewCommentText = null;
        }

        private static bool IsComment(HistoryItem historyItem) =>
            !historyItem.Comment.StartsWith(ClashData.HistoryStatus) && !historyItem.Comment.StartsWith(ClashData.HistoryRoleShort);

        [RelayCommand]
        private void ExecuteEnterKey(KeyEventArgs args)
        {
            if (args?.Key == Key.Enter && !NewCommentText.IsNullOrEmpty())
            {
                WriteNewComment();
                Keyboard.ClearFocus();
            }
        }

        [RelayCommand]
        private void CopyId(ClashObject clashObject)
        {
            Clipboard.SetText(clashObject.Id.ToString());
        }

        [RelayCommand(CanExecute = nameof(IsUIDocumentActive))]
        private void SelectElements()
        {
            var ids = SelectedClashResult
                .ClashObjects
                .Select(x => new ElementId(x.Id))
                .ToList();

            RevitAPI.UIDocument.Selection.SetElementIds(ids);
        }

        [RelayCommand(CanExecute = nameof(IsUIDocumentActive))]
        private void SectionBox() => ExEvent.Raise();
        private void SetSectionBox()
        {
            if (SelectedClashResult == null)
                return;

            var doc = RevitAPI.Document;

            // The elements of this model; an element of a link cannot be isolated.
            var ids = SelectedClashResult
                .ClashObjects
                .Select(x => new ElementId(x.Id))
                .Where(id => id.ToElement(doc) != null)
                .ToList();

            if (ids.Count == 0)
            {
                MessageDialog.Show(Strings.Clash_NoElements, icon: MessageIcon.Warning);
                return;
            }

            var view3D = doc.GetView3D(string.Format(Strings.Clash_ViewName, _username));

            var padding = (Padding / 2).FromMillimeters();
            var offset = new XYZ(padding, padding, padding);
            var clashPoint = GetRevitPoint(doc, SelectedClashResult.ClashPoint);

            using (var t = new Transaction(doc, Strings.Clash_CropTransaction))
            {
                t.Start();

                view3D.SetSectionBox(new BoundingBoxXYZ { Min = clashPoint - offset, Max = clashPoint + offset });

                view3D.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                if (IsolateElements)
                {
                    view3D.IsolateElementsTemporary(ids);
                }

                t.Commit();
            }

            view3D.ToUIView()?.ZoomToFit();
        }

        // Checks if the elements of the clash still intersect and sets the clash fixed or active by the result.
        [RelayCommand(CanExecute = nameof(IsUIDocumentActive))]
        private void CheckIntersection()
        {
            var doc = RevitAPI.Document;
            var clashResult = SelectedClashResult;

            // The elements of one model are both in this one; an element of another model is taken from the link of that model.
            var isOneModel = clashResult.ClashObjects.Select(o => o.DocName).Distinct().Count() == 1;
            var links = isOneModel ? [] : doc.ToElements<RevitLinkInstance>();

            var solids = new List<Solid>();
            foreach (var clashObject in clashResult.ClashObjects)
            {
                var modelName = Path.GetFileNameWithoutExtension(clashObject.DocName);
                var link = links.FirstOrDefault(l => l.Name.StartsWith(modelName + ".rvt", StringComparison.OrdinalIgnoreCase));
                var elementDoc = link == null ? doc : link.GetLinkDocument();
                if (elementDoc == null)
                {
                    MessageDialog.Show(string.Format(Strings.Clash_LinkNotLoaded, modelName), icon: MessageIcon.Warning);
                    return;
                }

                var element = new ElementId(clashObject.Id).ToElement(elementDoc);
                if (element == null)
                {
                    // Not in this model and no link of its model: the link is not loaded.
                    var isLinkMissing = !isOneModel && link == null && !doc.Title.StartsWith(modelName, StringComparison.OrdinalIgnoreCase);
                    MessageDialog.Show(isLinkMissing ? string.Format(Strings.Clash_LinkNotLoaded, modelName) : Strings.Clash_ElementMissing, icon: MessageIcon.Warning);
                    return;
                }

                var solid = element.ToSolid();
                if (solid == null)
                {
                    MessageDialog.Show(Strings.Clash_IntersectError, icon: MessageIcon.Warning);
                    return;
                }

                solids.Add(link == null ? solid : SolidUtils.CreateTransformed(solid, link.GetTotalTransform()));
            }

            if (solids.Count != 2)
            {
                MessageDialog.Show(Strings.Clash_ElementMissing, icon: MessageIcon.Warning);
                return;
            }

            try
            {
                var intersection = BooleanOperationsUtils.ExecuteBooleanOperation(solids[0], solids[1], BooleanOperationsType.Intersect);
                var status = intersection.Volume == 0 ? ClashData.StatusFixed : ClashData.StatusActive;
                if (clashResult.Status != status)
                {
                    ApplyStatus(clashResult, status);
                    SetActiveClashesPercent();
                    RefreshClashResults();
                }
            }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException)
            {
                MessageDialog.Show(Strings.Clash_IntersectError, icon: MessageIcon.Warning);
            }
        }

        [RelayCommand(CanExecute = nameof(IsClashTestSelected))]
        private void Sync()
        {
            // The own changes first: the history file then has them for everyone, merged with the changes of others.
            SaveHistory();

            var reportDate = File.GetLastWriteTime(XmlFilePath).ToString("dd-MM-yyyy H:mm");
            if (reportDate != ReportDate)
            {
                try
                {
                    _xDoc = XDocument.Load(XmlFilePath);
                }
                catch
                {
                    MessageDialog.Show(Strings.Clash_ReportIncomplete, icon: MessageIcon.Error);
                    return;
                }

                ReportDate = reportDate;

                // The same test is read again from the new report: the same clash stays selected by its name.
                var testName = SelectedClashTest.Name;
                LoadClashTests();
                SelectedClashTest = _clashTests.FirstOrDefault(t => t.Name == testName) ?? _clashTests.FirstOrDefault();
            }
            else
            {
                GetClashHistories(SelectedClashTest);
                SetActiveClashesPercent();
                RefreshClashResults();
            }

            SyncTime = DateTime.Now.ToString("H:mm");
        }

        private static bool IsHistoryItemsEqual(HistoryItem historyItem1, HistoryItem historyItem2)
        {
            return historyItem1.Date == historyItem2.Date && historyItem1.Author == historyItem2.Author && historyItem1.Comment == historyItem2.Comment;
        }

        // A point of the Navisworks report, in meters of the shared coordinates, in the internal coordinates of the model.
        private static XYZ GetRevitPoint(Document doc, XYZ clashPoint)
        {
            var basePoint = new FilteredElementCollector(doc)
                .OfCategory(BuiltInCategory.OST_ProjectBasePoint)
                .OfClass(typeof(BasePoint))
                .Cast<BasePoint>()
                .First();

            var angle = basePoint.get_Parameter(BuiltInParameter.BASEPOINT_ANGLETON_PARAM).AsDouble();
            var baseX = basePoint.get_Parameter(BuiltInParameter.BASEPOINT_EASTWEST_PARAM).AsDouble();
            var baseY = basePoint.get_Parameter(BuiltInParameter.BASEPOINT_NORTHSOUTH_PARAM).AsDouble();
            var baseZ = basePoint.get_Parameter(BuiltInParameter.BASEPOINT_ELEVATION_PARAM).AsDouble();

            var meter = 1000d.FromMillimeters();
            var x = clashPoint.X * meter - baseX;
            var y = clashPoint.Y * meter - baseY;
            var z = clashPoint.Z * meter - baseZ;

            var rotatedX = x * Math.Cos(angle) - y * Math.Sin(angle);
            var rotatedY = x * Math.Sin(angle) + y * Math.Cos(angle);

            return basePoint.Position + new XYZ(rotatedX, rotatedY, z);
        }

        private void LoadClashTests()
        {
            _clashTests.Clear();
            foreach (var xClashTest in _xDoc.Descendants("clashtest").Where(c => c.Descendants("clashresult").Any()))
            {
                _clashTests.Add(new ClashTest(xClashTest.Attribute("name").Value));
            }
        }

        private void GetClashResults(ClashTest clashTest)
        {
            clashTest.ClashResults.Clear();

            var xClashTest = _xDoc.Descendants("clashtest").FirstOrDefault(r => r.Attribute("name").Value == clashTest.Name);

            var i = 1;
            foreach (var xClashResult in xClashTest.Descendants("clashresult").OrderBy(x => x.Attribute("name").Value, new NaturalComparer()).ToList())
            {
                var xPoint = xClashResult.Descendants("pos3f").FirstOrDefault();
                var clashResult = new ClashResult()
                {
                    Parent = clashTest,
                    Number = i,
                    Name = xClashResult.Attribute("name")?.Value,
                    ImagePath = _xmlDirectory.AppendPath(xClashResult.Attribute("href")?.Value.Replace(@"\", @"\\") ?? string.Empty),
                    ClashPoint = xPoint == null ? XYZ.Zero : new XYZ
                    (
                        double.Parse(xPoint.Attribute("x").Value, CultureInfo.InvariantCulture),
                        double.Parse(xPoint.Attribute("y").Value, CultureInfo.InvariantCulture),
                        double.Parse(xPoint.Attribute("z").Value, CultureInfo.InvariantCulture)
                    ),
                    // "A-1 : Level 1" gives the level after the grid.
                    LevelName = xClashResult.Element("gridlocation")?.Value.Split(':').Last().Trim(),
                    CreatedDate = GetCreatedDate(xClashResult.Element("createddate")?.Element("date"))
                };

                foreach (var xClashObject in xClashResult.Descendants("clashobject"))
                {
                    var nodes = xClashObject.Descendants("node").ToList();

                    var stringId = xClashObject.Element("smarttags")?
                        .Descendants("name").FirstOrDefault(t => t.Value == ClashData.NavisworksObjectId)?.Parent.Element("value").Value;

                    if (stringId.IsNullOrEmpty())
                        stringId = xClashObject.Element("objectattribute")?.Element("value").Value;

                    // The path of the object in the selection tree: ..., the model, ..., the family, the type.
                    var clashObject = new ClashObject()
                    {
                        Id = int.TryParse(stringId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : 0,
                        DocName = nodes.ElementAtOrDefault(2)?.Value,
                        FamilyName = nodes.ElementAtOrDefault(4)?.Value,
                        Type = nodes.ElementAtOrDefault(5)?.Value,
                    };
                    
                    clashResult.ClashObjects.Add(clashObject);
                }

                i++;
                clashTest.ClashResults.Add(clashResult);
            }

            clashTest.FilteredClashResults = CollectionViewSource.GetDefaultView(clashTest.ClashResults);
            clashTest.FilteredClashResults.Filter = item =>
            {
                var clashResult = (ClashResult)item;

                bool statusFilter = SelectedStatusToFilter.IsNullOrEmpty() || clashResult.Status == SelectedStatusToFilter;
                bool levelFilter = SelectedLevelToFilter.IsNullOrEmpty() || clashResult.LevelName == SelectedLevelToFilter;
                bool sectionFilter = SelectedSectionToFilter.IsNullOrEmpty() || clashResult.AssignedTo == SelectedSectionToFilter || IsLeftEqualRight;
                bool familyNameFilter = SelectedFamilyNameToFilter.IsNullOrEmpty() || clashResult.ClashObjects.Select(cl => cl.FamilyName).Contains(SelectedFamilyNameToFilter);

                bool userFilter = _userFilterVM == null ||
                    (ContainsBothElements && clashResult.ClashObjects.Select(cl => cl.Id).All(id => _userFilterVM.FilteredIds.Contains(id))) ||
                    (!ContainsBothElements && clashResult.ClashObjects.Select(cl => cl.Id).Any(id => _userFilterVM.FilteredIds.Contains(id)));

                return statusFilter && levelFilter && sectionFilter && familyNameFilter && userFilter;
            };
        }
        private string GetCreatedDate(XElement element)
        {
            if (element == null)
                return null;

            var day = int.Parse(element.Attribute("day").Value).ToString("00");
            var month = int.Parse(element.Attribute("month").Value).ToString("00");

            return $"{day}-{month}-{element.Attribute("year").Value}";
        }

        private void RefreshClashResults()
        {
            if (SelectedClashTest == null)
                return;

            SelectedClashTest.FilteredClashResults.Refresh();

            // The same clash stays selected if the filters still show it.
            var clashResults = SelectedClashTest.FilteredClashResults.Cast<ClashResult>().ToList();
            SelectedClashResult = clashResults.FirstOrDefault(c => c.Name == SelectedClashResult?.Name && c.Parent.Name == SelectedClashResult?.Parent.Name)
                ?? clashResults.FirstOrDefault();
        }

        private static IEnumerable<HistoryItem> ReadHistoryItems(XElement xClashResult) => xClashResult
            .Elements("comment")
            .Select(x => new HistoryItem(x.Element("text").Value)
            {
                Author = x.Attribute("author").Value,
                Date = x.Attribute("date").Value
            });

        private void GetClashHistories(ClashTest clashTest)
        {
            if (clashTest == null)
                return;

            var xClashTest = ReadHistory()?.Descendants("clashTest").FirstOrDefault(r => r.Attribute("name")?.Value == clashTest.Name);
            if (xClashTest == null)
                return;

            var clashResults = clashTest.ClashResults.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First());

            var missingNames = new List<string>();
            foreach (var xClashResult in xClashTest.Descendants("clashResult"))
            {
                var name = xClashResult.Attribute("name").Value;
                if (!clashResults.TryGetValue(name, out var clashResult))
                {
                    missingNames.Add(name);
                    continue;
                }

                foreach (var historyItem in ReadHistoryItems(xClashResult))
                {
                    if (!clashResult.HistoryItems.Any(h => IsHistoryItemsEqual(h, historyItem)))
                        clashResult.HistoryItems.Add(historyItem);
                }

                clashResult.HistoryItems = new(clashResult.HistoryItems.OrderByDescending(c => c.Time));

                var lastStatusHistoryItem = clashResult.HistoryItems.FirstOrDefault(c => c.Comment.StartsWith(ClashData.HistoryStatus));
                if (lastStatusHistoryItem != null)
                {
                    var index = lastStatusHistoryItem.Comment.IndexOf("=>");
                    clashResult.Status = lastStatusHistoryItem.Comment.Substring(index + 3);
                    clashResult.HasHistoryItems = true;
                }

                var lastRoleHistoryItem = clashResult.HistoryItems.FirstOrDefault(c => c.Comment.StartsWith(ClashData.HistoryRoleShort));
                if (lastRoleHistoryItem != null)
                {
                    // "<HistoryRole> <Department> <role>", with the comment on the second line.
                    var lines = lastRoleHistoryItem.Comment.Split('\n');
                    var index = lines[0].IndexOf(ClashData.Department);
                    clashResult.AssignedTo = lines[0].Substring(index + ClashData.Department.Length + 1);
                    clashResult.IsLeftSelected = clashResult.AssignedTo == LeftSection;
                    clashResult.HasHistoryItems = true;

                    if (lines.Length == 2)
                        clashResult.LastComment = lines[1];
                }

                if (clashResult.LastComment.IsNullOrEmpty())
                {
                    var lastCommentItem = clashResult.HistoryItems.FirstOrDefault(IsComment);
                    if (lastCommentItem != null)
                        clashResult.LastComment = lastCommentItem.Comment;
                }
                else
                {
                    var firstItem = clashResult.HistoryItems.FirstOrDefault(c => !c.Comment.StartsWith(ClashData.HistoryStatus));
                    if (firstItem != null && !firstItem.Comment.StartsWith(ClashData.HistoryRoleShort))
                    {
                        clashResult.LastComment = firstItem.Comment;
                    }
                }
            }

            // The clashes Navisworks no longer finds leave the history.
            if (missingNames.Count != 0 && IsWorkFile)
            {
                UpdateHistory(xDoc =>
                {
                    var xTest = xDoc.Descendants("clashTest").FirstOrDefault(r => r.Attribute("name")?.Value == clashTest.Name);
                    if (xTest == null)
                        return;

                    xTest.Descendants("clashResult").Where(r => missingNames.Contains(r.Attribute("name")?.Value)).Remove();

                    if (!xTest.Descendants("clashResult").Any())
                        xTest.Remove();
                });
            }
        }

        // The history of the earlier version of the plugin, in "<report>_Синхронизация.xml": its tags are written as they were.
        private void GetOldTypeClashHistories(ClashTest clashTest)
        {
            var path = Directory.GetFiles(_xmlDirectory, ClashData.OldSyncFilePattern, SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (path == null)
                return;

            var xClashTest = XDocument.Load(path).Descendants("clahtest").FirstOrDefault(r => r.Attribute("name").Value == clashTest.Name);
            if (xClashTest == null)
                return;

            foreach (var xClashResult in xClashTest.Descendants("clash"))
            {
                var clashResult = clashTest.ClashResults.FirstOrDefault(cl => cl.Name == xClashResult.Attribute("name").Value);
                if (clashResult == null)
                    continue;

                var status = xClashResult.Attribute("status").Value;
                if (status == ClashData.StatusInWork)
                    status = ClashData.StatusActive;

                var comment = xClashResult.Attribute("coment").Value;
                var author = xClashResult.Attribute("autor").Value;

                var historyItem = comment.IsNullOrEmpty()
                    ? new HistoryItem(ClashData.StatusActive, status) { Author = author, Date = string.Empty }
                    : new HistoryItem(comment) { Author = author, Date = string.Empty };

                // Only what is not in the new history yet: it is then written there by the next save.
                if (!clashResult.HistoryItems.Any(h => IsHistoryItemsEqual(h, historyItem)) && !(comment.IsNullOrEmpty() && status == ClashData.StatusActive))
                {
                    clashResult.HistoryItems.Add(historyItem);
                    clashResult.IsModified = true;
                }

                clashResult.HistoryItems = new(clashResult.HistoryItems.OrderByDescending(c => c.Time));

                var lastComment = clashResult.HistoryItems.FirstOrDefault(IsComment)?.Comment;
                if (lastComment != null && clashResult.LastComment.IsNullOrEmpty())
                    clashResult.LastComment = lastComment;

                var lastStatusHistoryItem = clashResult.HistoryItems.FirstOrDefault(c => c.Comment.StartsWith(ClashData.HistoryStatus))?.Comment;
                if (lastStatusHistoryItem != null)
                {
                    var index = lastStatusHistoryItem.IndexOf("=>");
                    clashResult.Status = lastStatusHistoryItem.Substring(index + 3);
                }
                else
                {
                    clashResult.Status = status;
                }

                clashResult.HasHistoryItems = true;
            }

            if (IsWorkFile)
                SaveHistory();
        }

        // Writes the changed clashes to the history file, with the comments others added meanwhile.
        private void SaveHistory()
        {
            var changed = _clashTests.SelectMany(t => t.ClashResults).Where(r => r.IsModified).ToList();
            if (changed.Count == 0)
                return;

            var isSaved = UpdateHistory(xDoc =>
            {
                foreach (var clashTest in changed.GroupBy(r => r.Parent))
                {
                    var xClashTest = xDoc.Descendants("clashTest").FirstOrDefault(r => r.Attribute("name")?.Value == clashTest.Key.Name);
                    if (xClashTest == null)
                    {
                        xClashTest = new XElement("clashTest", new XAttribute("name", clashTest.Key.Name));
                        xDoc.Root.Add(xClashTest);
                    }

                    var xClashResults = xClashTest.Element("clashResults");
                    if (xClashResults == null)
                    {
                        xClashResults = new XElement("clashResults");
                        xClashTest.Add(xClashResults);
                    }

                    foreach (var clashResult in clashTest)
                    {
                        var historyItems = clashResult.HistoryItems.ToList();

                        var xClashResult = xClashTest.Descendants("clashResult").FirstOrDefault(r => r.Attribute("name")?.Value == clashResult.Name);
                        if (xClashResult != null)
                        {
                            historyItems.AddRange(ReadHistoryItems(xClashResult).Where(f => !historyItems.Any(h => IsHistoryItemsEqual(h, f))).ToList());
                            xClashResult.Remove();
                        }

                        xClashResults.Add(new XElement("clashResult",
                            new XAttribute("name", clashResult.Name),
                            new XAttribute("status", clashResult.Status),

                            from historyItem in historyItems.OrderByDescending(h => h.Time)
                            select new XElement("comment",
                                new XAttribute("author", historyItem.Author),
                                new XAttribute("date", historyItem.Date),
                                new XElement("text", historyItem.Comment)
                            )
                        ));
                    }
                }
            });

            if (!isSaved)
                return;

            // Saved changes can no longer be undone by clicking the old status or role again.
            foreach (var clashResult in changed)
            {
                clashResult.IsModified = false;
                foreach (var historyItem in clashResult.HistoryItems)
                {
                    historyItem.OldStatus = null;
                    historyItem.OldRole = null;
                }
            }
        }

        // The history file is shared by the users of the report, on their own computers: it is opened for one of them at a time,
        // for the whole reading, changing and writing, so that nobody writes over the changes of another.
        private FileStream OpenHistory(bool forWriting)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    return forWriting
                        ? new FileStream(_syncXDocPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)
                        : new FileStream(_syncXDocPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                }
                catch (IOException) when (waited.Elapsed < HistoryLockTimeout && File.Exists(_syncXDocPath))
                {
                    Thread.Sleep(200);
                }
            }
        }

        private XDocument ReadHistory()
        {
            if (!File.Exists(_syncXDocPath))
                return null;

            try
            {
                using var stream = OpenHistory(forWriting: false);
                return XDocument.Load(stream);
            }
            catch (IOException)
            {
                MessageDialog.Show(Strings.Clash_SyncTimeout, icon: MessageIcon.Warning);
            }
            catch
            {
                MessageDialog.Show(Strings.Clash_SyncError, icon: MessageIcon.Warning);
            }

            return null;
        }

        private bool UpdateHistory(Action<XDocument> update)
        {
            try
            {
                using var stream = OpenHistory(forWriting: true);

                var xDoc = stream.Length == 0 ? new XDocument() : XDocument.Load(stream);
                if (xDoc.Root == null)
                    xDoc.Add(new XElement("clashTests"));

                update(xDoc);

                stream.SetLength(0);
                xDoc.Save(stream);
                return true;
            }
            catch (IOException)
            {
                MessageDialog.Show(Strings.Clash_SyncTimeout, icon: MessageIcon.Warning);
            }
            catch
            {
                MessageDialog.Show(Strings.Clash_SyncError, icon: MessageIcon.Warning);
            }

            return false;
        }

        // A copy of the history a day, in the archive folder.
        private void ArchiveHistory()
        {
            var archivePath = Path.Combine(Path.GetDirectoryName(_syncXDocPath), ClashData.ArchiveFolder,
                $"{Path.GetFileNameWithoutExtension(_syncXDocPath)}_{DateTime.Today:ddMMyy}.xml");

            if (File.Exists(archivePath))
                return;

            try
            {
                File.Copy(_syncXDocPath, archivePath);
            }
            catch { }
        }

        private bool IsUIDocumentActive() => RevitAPI.UIDocument != null;
        private bool IsWriteCommentEnabled() => !NewCommentText.IsNullOrEmpty();
        private bool IsClashTestSelected() => SelectedClashTest != null;
    }
}