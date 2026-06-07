using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace UserPermissionSummaryApp
{
    public partial class MainWindow : Window
    {
        private System.Collections.ObjectModel.ObservableCollection<string> _recentUrls = new();
        private readonly Services.SalesforceClient _client = new();
        private string? _currentSid;
        private string? _currentInstanceUrl;

        // last-loaded data
        private Models.UserSummary? _lastUser;
        private System.Collections.Generic.List<Models.PermissionSet>? _lastAssigned;
        private System.Collections.Generic.List<Models.ObjectPermission>? _lastObjectPerms;
        private System.Collections.Generic.List<Models.FieldPermission>? _lastFieldPerms;
        private System.Collections.ObjectModel.ObservableCollection<Models.EffectiveObjectRow>? _lastEffectiveObjects;
        private System.Collections.ObjectModel.ObservableCollection<Models.EffectiveFieldRow>? _lastEffectiveFields;
        private System.Collections.ObjectModel.ObservableCollection<Models.EffectiveFeatureRow>? _lastEffectiveFeatures;
        private readonly string _recentUrlsFilePath;
        private readonly string _logFilePath;
        private static readonly System.Text.RegularExpressions.Regex ApiVersionRegex = new("^v\\d{2}\\.\\d$", System.Text.RegularExpressions.RegexOptions.Compiled);

        private readonly System.Windows.Threading.DispatcherTimer _featureDebounce = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private readonly System.Windows.Threading.DispatcherTimer _objectDebounce = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private readonly System.Windows.Threading.DispatcherTimer _fieldDebounce = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };

        public MainWindow()
        {
            _recentUrlsFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UserPermissionSummaryApp", "recent_urls.txt");
            _logFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UserPermissionSummaryApp", "app.log");
            InitializeComponent();

            UrlComboBox.ItemsSource = _recentUrls;
            LoadRecentUrls();
            _client.QueryStatusCallback = UpdateStatus;
            ApiVersionTextBox.Text = _client.ApiVersion;

            // sample placeholder data
            FeatureDataGrid.ItemsSource = new System.Collections.ObjectModel.ObservableCollection<object>();
            ObjectDataGrid.ItemsSource = new System.Collections.ObjectModel.ObservableCollection<object>();
            FieldDataGrid.ItemsSource = new System.Collections.ObjectModel.ObservableCollection<object>();
            _featureDebounce.Tick += (s,e) => { _featureDebounce.Stop(); ApplyFeatureFilter(); };
            _objectDebounce.Tick += (s,e) => { _objectDebounce.Stop(); ApplyObjectFilter(); };
            _fieldDebounce.Tick += (s,e) => { _fieldDebounce.Stop(); ApplyFieldFilter(); };
            PermissionSetFilterTextBox.TextChanged += (_,_) => ApplyPermissionSetFilter();
            UpdateStatus("Ready.");
        }

        private async void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (!TryGetApiVersion(out var apiVersion))
            {
                return;
            }
            _client.ApiVersion = apiVersion;

            var url = UrlComboBox.Text?.Trim();
            if (string.IsNullOrEmpty(url))
            {
                MessageBox.Show("Please enter an instance URL.");
                return;
            }

            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
            }

            SetBusy(true, "Opening Salesforce login...");
            try
            {
                _currentInstanceUrl = url;
                var sid = await _client.AuthenticateWithWebViewAsync(url);
                if (string.IsNullOrEmpty(sid))
                {
                    MessageBox.Show("Login was cancelled or no SID cookie was found.");
                    return;
                }

                _currentSid = sid;
                //AppendLog($"Authenticated SID=***** Instance={_currentInstanceUrl}");
                //MessageBox.Show("SID: " + sid);
                if (!_recentUrls.Contains(url))
                {
                    _recentUrls.Insert(0, url);
                    while (_recentUrls.Count > 10) _recentUrls.RemoveAt(_recentUrls.Count - 1);
                    SaveRecentUrls();
                }

                UpdateStatus("Authenticated. You can now load a user.");
                //MessageBox.Show("Authenticated (sid captured). You are now ready to query the org.");
            }
            catch (Exception ex)
            {
                 MessageBox.Show("Unable to connect: " + ex.Message);
                 //AppendLog("Connect error: " + ex.Message);
            }
            finally
            {
                SetBusy(false, _lastUser != null ? $"Ready. Loaded {_lastUser.Username}" : "Ready.");
            }
        }

        private void ExportButton_Click(object sender, RoutedEventArgs e)
        {
            if (_lastUser == null)
            {
                MessageBox.Show("No user loaded to export.");
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog();
            dlg.FileName = SanitizeFileName($"{_lastUser.LastName}{_lastUser.FirstName}_{_lastUser.Id}.{GetEnvironmentName(_currentInstanceUrl)}.xlsx");
            dlg.Filter = "Excel Workbook|*.xlsx";
            if (dlg.ShowDialog() == true)
            {
                Services.ExportService.ExportToFile(_lastUser, _currentInstanceUrl ?? "", _lastAssigned ?? new(), _lastObjectPerms ?? new(), _lastFieldPerms ?? new(), _lastEffectiveObjects ?? new(), _lastEffectiveFields ?? new(), _lastEffectiveFeatures ?? new(), dlg.FileName);
                MessageBox.Show("Exported to " + dlg.FileName);
            }
        }

        private static string SanitizeFileName(string name)
        {
            var clean = System.Text.RegularExpressions.Regex.Replace(name, "[^A-Za-z0-9_.]", "_");
            return clean;
        }

        private static string GetEnvironmentName(string? instanceUrl)
        {
            if (string.IsNullOrEmpty(instanceUrl)) return "UNKNOWN";
            try
            {
                var uri = new Uri(instanceUrl);
                var host = uri.Host;
                if (host.Contains("--"))
                {
                    var idx = host.IndexOf("--");
                    var after = host.Substring(idx + 2);
                    var dot = after.IndexOf('.');
                    return dot > 0 ? after.Substring(0, dot).ToUpperInvariant() : after.ToUpperInvariant();
                }
                if (host.EndsWith("salesforce.com", StringComparison.OrdinalIgnoreCase) || host.EndsWith("force.com", StringComparison.OrdinalIgnoreCase)) return "PROD";
                return host.Replace('.', '_').ToUpperInvariant();
            }
            catch { return "UNKNOWN"; }
        }

        private void UpdateStatus(string text)
        {
            StatusText.Text = text;
        }

        private bool TryGetApiVersion(out string apiVersion)
        {
            apiVersion = ApiVersionTextBox.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(apiVersion))
            {
                MessageBox.Show("Please enter an API version in the format v##.#, e.g. v66.0.");
                return false;
            }

            if (!ApiVersionRegex.IsMatch(apiVersion))
            {
                MessageBox.Show("API version must be in the format v##.#, for example v66.0.");
                return false;
            }

            return true;
        }

        private void AppendLog(string message)
        {
            try
            {
                var dir = Path.GetDirectoryName(_logFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                var line = DateTime.UtcNow.ToString("o") + " " + message + Environment.NewLine;
                File.AppendAllText(_logFilePath, line);
            }
            catch { }
        }

        private void SetBusy(bool isBusy, string message)
        {
            ConnectButton.IsEnabled = !isBusy;
            LoadUserButton.IsEnabled = !isBusy;
            ExportButton.IsEnabled = !isBusy && _lastUser != null;
            UpdateStatus(message);
        }

        private void LoadRecentUrls()
        {
            try
            {
                var directory = Path.GetDirectoryName(_recentUrlsFilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
                if (!File.Exists(_recentUrlsFilePath)) return;

                foreach (var line in File.ReadAllLines(_recentUrlsFilePath))
                {
                    var trimmed = line.Trim();
                    if (!string.IsNullOrEmpty(trimmed) && !_recentUrls.Contains(trimmed))
                    {
                        _recentUrls.Add(trimmed);
                    }
                }
            }
            catch { }
        }

        private void SaveRecentUrls()
        {
            try
            {
                var directory = Path.GetDirectoryName(_recentUrlsFilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
                File.WriteAllLines(_recentUrlsFilePath, _recentUrls.Take(10));
            }
            catch { }
        }

        private async Task<bool> ReauthenticateAsync(string reason)
        {
            var result = MessageBox.Show($"{reason}\n\nWould you like to sign in again now?", "Re-authenticate", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return false;
            if (string.IsNullOrEmpty(_currentInstanceUrl)) return false;

            SetBusy(true, "Re-authenticating...");
            try
            {
                var sid = await _client.AuthenticateWithWebViewAsync(_currentInstanceUrl);
                if (string.IsNullOrEmpty(sid))
                {
                    MessageBox.Show("Login was cancelled or no SID cookie was found.");
                    return false;
                }

                _currentSid = sid;
                    //AppendLog($"Re-authenticated SID={sid} Instance={_currentInstanceUrl}");
                UpdateStatus("Authenticated again. Ready to retry.");
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Re-authentication failed: " + ex.Message);
                    //AppendLog("Re-authentication failed: " + ex.Message);
                return false;
            }
            finally
            {
                SetBusy(false, _lastUser != null ? $"Ready. Loaded {_lastUser.Username}" : "Ready.");
            }
        }

        private void FeatureFilterTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _featureDebounce.Stop(); _featureDebounce.Start();
        }

        private void ObjectFilterTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _objectDebounce.Stop(); _objectDebounce.Start();
        }

        private void FieldFilterTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _fieldDebounce.Stop(); _fieldDebounce.Start();
        }

        private void FeatureShowCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyFeatureFilter();
        }

        private void ObjectShowCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyObjectFilter();
        }

        private void FieldShowCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyFieldFilter();
        }

        private void ApplyFeatureFilter()
        {
            if (_lastEffectiveFeatures == null) return;
            var filter = FeatureFilterTextBox.Text?.Trim() ?? "";
            var show = ((ComboBoxItem?)FeatureShowCombo.SelectedItem)?.Content?.ToString() ?? "All";
            var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_lastEffectiveFeatures);
            view.Filter = o => {
                var row = (Models.EffectiveFeatureRow)o;
                if (!string.IsNullOrEmpty(filter) && !((row.FieldName?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false) || (row.FieldLabel?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false))) return false;
                if (show == "Checked" && !row.Effective) return false;
                if (show == "Unchecked" && row.Effective) return false;
                return true;
            };
            view.Refresh();
        }

        private void ApplyObjectFilter()
        {
            if (_lastEffectiveObjects == null) return;
            var filter = ObjectFilterTextBox.Text?.Trim() ?? "";
            var show = ((ComboBoxItem?)ObjectShowCombo.SelectedItem)?.Content?.ToString() ?? "All";
            var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_lastEffectiveObjects);
            view.Filter = o => {
                var row = (Models.EffectiveObjectRow)o;
                if (!string.IsNullOrEmpty(filter) && !((row.SObjectType?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false) || (row.Label?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false))) return false;
                if (show == "Checked")
                {
                    // show rows where any permission is true
                    if (!(row.PermissionsCreate||row.PermissionsRead||row.PermissionsEdit||row.PermissionsDelete||row.PermissionsViewAllRecords||row.PermissionsModifyAllRecords||row.PermissionsViewAllFields)) return false;
                }
                if (show == "Unchecked")
                {
                    if (row.PermissionsCreate||row.PermissionsRead||row.PermissionsEdit||row.PermissionsDelete||row.PermissionsViewAllRecords||row.PermissionsModifyAllRecords||row.PermissionsViewAllFields) return false;
                }
                return true;
            };
            view.Refresh();
        }

        private void ApplyFieldFilter()
        {
            if (_lastEffectiveFields == null) return;
            var filter = FieldFilterTextBox.Text?.Trim() ?? "";
            var show = ((ComboBoxItem?)FieldShowCombo.SelectedItem)?.Content?.ToString() ?? "All";
            var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_lastEffectiveFields);
            view.Filter = o => {
                var row = (Models.EffectiveFieldRow)o;
                if (!string.IsNullOrEmpty(filter) && !((row.SObjectType?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false) || (row.FieldName?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false) || (row.FieldLabel?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false))) return false;
                if (show == "Checked") { if (!(row.PermissionsRead||row.PermissionsEdit)) return false; }
                if (show == "Unchecked") { if (row.PermissionsRead||row.PermissionsEdit) return false; }
                return true;
            };
            view.Refresh();
        }

        private async void LoadUserButton_Click(object sender, RoutedEventArgs e)
        {
            var username = UsernameTextBox.Text?.Trim();
            if (string.IsNullOrEmpty(username))
            {
                MessageBox.Show("Enter a username or user Id.");
                return;
            }

            await LoadUserAsync(username);
        }

        private async Task LoadUserAsync(string username)
        {
            if (!TryGetApiVersion(out var apiVersion))
            {
                return;
            }
            _client.ApiVersion = apiVersion;

            if (string.IsNullOrEmpty(_currentSid) || string.IsNullOrEmpty(_currentInstanceUrl))
            {
                MessageBox.Show("Please connect to an instance first.");
                return;
            }

            SetBusy(true, "Loading user summary...");
            try
            {
                var user = await GetUserAsync(username);
                if (user == null)
                {
                    MessageBox.Show($"User '{username}' not found.");
                    //AppendLog($"User not found: {username}");
                    return;
                }

                await PopulateUserDataAsync(user);
                //AppendLog($"Loaded user: {user.Username} Id={user.Id}");
                UpdateStatus($"Loaded {user.Username}.");
            }
            catch (Services.SalesforceAuthenticationException authEx)
            {
                if (await ReauthenticateAsync("Session expired or unauthorized access."))
                {
                    await LoadUserAsync(username);
                }
                else
                {
                    MessageBox.Show(authEx.Message);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Unable to load user: " + ex.Message);
                //AppendLog("LoadUser error: " + ex.Message);
            }
            finally
            {
                SetBusy(false, _lastUser != null ? $"Ready. Loaded {_lastUser.Username}" : "Ready.");
            }
        }

        private async Task<Models.UserSummary?> GetUserAsync(string username)
        {
            if ((username.Length >= 15 && username.Length <= 18) && !username.Contains("@"))
            {
                return await _client.GetUserByIdAsync(_currentInstanceUrl!, _currentSid!, username);
            }

            return await _client.GetUserByUsernameAsync(_currentInstanceUrl!, _currentSid!, username);
        }

        private async Task PopulateUserDataAsync(Models.UserSummary user)
        {
            UserTitle.Text = $"{user.FirstName ?? ""} {user.LastName ?? ""} (Id: {user.Id ?? ""}, Username: {user.Username ?? ""})";
            UserProfile.Text = $", Profile: {user.ProfileName ?? "N/A"}";
            UserRole.Text = $", Role: {user.UserRoleName ?? "N/A"}";

            if (string.IsNullOrEmpty(user.Id))
            {
                MessageBox.Show("User record missing Id.");
                return;
            }

            var assigned = await _client.GetAssignedPermissionSetsAsync(_currentInstanceUrl!, _currentSid!, user.Id!);
            Models.PermissionSet? profilePs = null;
            if (!string.IsNullOrEmpty(user.ProfileId))
            {
                profilePs = await _client.GetPermissionSetByProfileIdAsync(_currentInstanceUrl!, _currentSid!, user.ProfileId!);
            }

            var parentNames = assigned.Select(p => p.Name).Where(n => !string.IsNullOrEmpty(n)).Select(n => n!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (profilePs != null && !string.IsNullOrEmpty(profilePs.Name))
            {
                parentNames.Add(profilePs.Name!);
            }

            var safeParentNames = parentNames.Where(n => !string.IsNullOrEmpty(n)).ToList();
            var objectPerms = await _client.GetObjectPermissionsForParentsAsync(_currentInstanceUrl!, _currentSid!, safeParentNames);
            var effectiveObjects = new Dictionary<string, Models.EffectiveObjectRow>(StringComparer.OrdinalIgnoreCase);
            this.StatusText.Text = "Loading user summary... (Processing object permissions)";
            foreach (var op in objectPerms)
            {
                var sTypeKey = op.SObjectType ?? string.Empty;
                if (!effectiveObjects.TryGetValue(sTypeKey, out var row))
                {
                    row = new Models.EffectiveObjectRow { SObjectType = op.SObjectType}; //, Label = string.IsNullOrEmpty(op.ParentLabel) ? op.SObjectType ?? string.Empty : op.ParentLabel 
                    effectiveObjects[sTypeKey] = row;
                }

                if(op.PermissionsCreate){
                    row.PermissionsCreate = true;
                    row.ObjectCreateGrantingPermissionSets.Add(op.ParentName ?? "Unknown");
                }

                if(op.PermissionsRead){
                    row.PermissionsRead = true;
                    row.ObjectReadGrantingPermissionSets.Add(op.ParentName ?? "Unknown");
                }

                if(op.PermissionsEdit){
                    row.PermissionsEdit = true;
                    row.ObjectEditGrantingPermissionSets.Add(op.ParentName ?? "Unknown");
                }
                if(op.PermissionsDelete){
                    row.PermissionsDelete = true;
                    row.ObjectDeleteGrantingPermissionSets.Add(op.ParentName ?? "Unknown");
                }
                if(op.PermissionsViewAllRecords){
                    row.PermissionsViewAllRecords = true;
                    row.ObjectViewAllGrantingPermissionSets.Add(op.ParentName ?? "Unknown");
                }
                if(op.PermissionsModifyAllRecords){
                    row.PermissionsModifyAllRecords = true;
                    row.ObjectModifyAllGrantingPermissionSets.Add(op.ParentName ?? "Unknown");
                }
                if(op.PermissionsViewAllFields){
                    row.PermissionsViewAllFields = true;
                    row.ObjectViewAllFieldsGrantingPermissionSets.Add(op.ParentName ?? "Unknown");
                }

            }

            _lastEffectiveObjects = new System.Collections.ObjectModel.ObservableCollection<Models.EffectiveObjectRow>(effectiveObjects.Values);
            ObjectDataGrid.ItemsSource = _lastEffectiveObjects;

            
            var fieldPerms = await _client.GetFieldPermissionsForParentsAsync(_currentInstanceUrl!, _currentSid!, safeParentNames);
            var sobjects = fieldPerms.Select(fp => fp.SObjectType).Where(s => !string.IsNullOrEmpty(s)).Select(s => s!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            //var labels = await _client.GetFieldLabelsForSObjectsAsync(_currentInstanceUrl!, _currentSid!, sobjects);
            this.StatusText.Text = "Loading user summary... (Processing field-level permissions)";
            /*
            foreach (var fp in fieldPerms)
            {
                var key = (fp.SObjectType ?? string.Empty) + "." + (fp.FieldName ?? string.Empty);
                if (labels.TryGetValue(key, out var lab) && lab != null)
                {
                    fp.FieldLabel = lab;
                }
            }
            */

            var effectiveFields = new Dictionary<string, Models.EffectiveFieldRow>(StringComparer.OrdinalIgnoreCase);
            foreach (var fp in fieldPerms)
            {
                var key = (fp.SObjectType ?? string.Empty) + "." + (fp.FieldName ?? string.Empty);
                if (!effectiveFields.TryGetValue(key, out var frow))
                {
                    frow = new Models.EffectiveFieldRow { SObjectType = fp.SObjectType, FieldName = fp.FieldName, FieldLabel = fp.FieldLabel };
                    effectiveFields[key] = frow;
                }

                if(fp.PermissionsRead){
                    frow.PermissionsRead = true;
                    frow.FieldReadGrantingPermissionSets.Add(fp.ParentName ?? "Unknown");
                }
                if(fp.PermissionsEdit){
                    frow.PermissionsEdit = true;
                    frow.FieldEditGrantingPermissionSets.Add(fp.ParentName ?? "Unknown");
                }
            }

            _lastEffectiveFields = new System.Collections.ObjectModel.ObservableCollection<Models.EffectiveFieldRow>(effectiveFields.Values);
            FieldDataGrid.ItemsSource = _lastEffectiveFields;

            var boolFields = await _client.DescribePermissionSetBooleanFieldsAsync(_currentInstanceUrl!, _currentSid!);
            var fieldNames = boolFields.Select(b => b.Name).Where(n => !string.IsNullOrEmpty(n)).ToList();

            var psRecordMap = new Dictionary<string, Newtonsoft.Json.Linq.JObject>(StringComparer.OrdinalIgnoreCase);
            async Task AddPermissionSetRecordsAsync(System.Collections.Generic.IEnumerable<string> fields)
            {
                if (!fields.Any()) return;
                var records = await _client.GetPermissionSetRecordsByNamesAsync(_currentInstanceUrl!, _currentSid!, safeParentNames, fields);
                foreach (var rec in records)
                {
                    var key = (string?)(rec["Id"] ?? rec["Name"]) ?? string.Empty;
                    if (string.IsNullOrEmpty(key)) continue;
                    if (!psRecordMap.TryGetValue(key, out var existing))
                    {
                        psRecordMap[key] = (Newtonsoft.Json.Linq.JObject)rec.DeepClone();
                        continue;
                    }

                    foreach (var prop in rec.Properties())
                    {
                        if (!existing.ContainsKey(prop.Name))
                        {
                            existing[prop.Name] = prop.Value;
                        }
                    }
                }
            }

            var firstGroup = fieldNames.Take(fieldNames.Count / 2).ToList();
            var secondGroup = fieldNames.Skip(fieldNames.Count / 2).ToList();
            await AddPermissionSetRecordsAsync(firstGroup);
            await AddPermissionSetRecordsAsync(secondGroup);
            var psRecords = psRecordMap.Values.ToList();
            var psMetaRecords = await _client.GetPermissionSetRecordsByNamesAsync(_currentInstanceUrl!, _currentSid!, safeParentNames, new string[] { "IsOwnedByProfile" });

            var nameToPs = assigned.Where(a => !string.IsNullOrEmpty(a.Name)).ToDictionary(a => a.Name!, StringComparer.OrdinalIgnoreCase);
            foreach (var rec in psMetaRecords)
            {
                var name = (string)(rec["Name"] ?? string.Empty);
                if (string.IsNullOrEmpty(name)) continue;
                if (!nameToPs.ContainsKey(name))
                {
                    assigned.Add(new Models.PermissionSet
                    {
                        Name = name,
                        Label = (string)(rec["Label"] ?? string.Empty),
                        IsOwnedByProfile = (bool?)(rec["IsOwnedByProfile"] ?? false) ?? false
                    });
                }
            }

            this.StatusText.Text = "Loading user summary... (Processing feature permissions)";
            var effectiveFeatures = new System.Collections.ObjectModel.ObservableCollection<Models.EffectiveFeatureRow>();
            foreach (var (name, label) in boolFields)
            {
                var eff = false;
                List<string> permissionSetsWithFeature = new List<string>();
                foreach (var rec in psRecords)
                {
                    if (rec.TryGetValue(name, out var token) && token != null && token.Type == Newtonsoft.Json.Linq.JTokenType.Boolean && (bool)token)
                    {
                        eff = true;
                        permissionSetsWithFeature.Add(rec["Name"].ToString());
                        //break; //commented out to collect all permission sets that grant the feature, not just the first one
                    }
                }
                effectiveFeatures.Add(new Models.EffectiveFeatureRow { FieldName = name, FieldLabel = label, Effective = eff, FeatureGrantingPermissionSets = permissionSetsWithFeature });
            }

            _lastEffectiveFeatures = effectiveFeatures;
            FeatureDataGrid.ItemsSource = _lastEffectiveFeatures;

            _lastUser = user;
            _lastAssigned = assigned;
            _lastObjectPerms = objectPerms;
            _lastFieldPerms = fieldPerms;
            PermissionSetsDataGrid.ItemsSource = _lastAssigned;
            ApplyPermissionSetFilter();
        }

        private void PermissionSetFilterTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyPermissionSetFilter();
        }

        private void ApplyPermissionSetFilter()
        {
            if (_lastAssigned == null) return;
            var filter = PermissionSetFilterTextBox.Text?.Trim() ?? "";
            var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_lastAssigned);
            view.Filter = o => {
                var ps = (Models.PermissionSet)o;
                if (string.IsNullOrEmpty(filter)) return true;
                return (ps.Name?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false) || (ps.Label?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false);
            };
            view.Refresh();
        }

        private void Cell_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is FrameworkElement element)
            {
                // Find the parent Grid holding both the TextBlock and the Popup
                DependencyObject parent = System.Windows.Media.VisualTreeHelper.GetParent(element);
                
                while (parent != null && parent is not Grid)
                {
                    parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
                }

                if (parent is Grid grid)
                {
                    // Find the Popup within the Grid and open it
                    foreach (var child in grid.Children)
                    {
                        if (child is Popup popup)
                        {
                            popup.IsOpen = true;
                            break;
                        }
                    }
                }
            }
        }

        private void Cell_MouseLeave(object sender, MouseEventArgs e)
        {
            if (sender is FrameworkElement element)
            {
                DependencyObject parent = System.Windows.Media.VisualTreeHelper.GetParent(element);
                while (parent != null && parent is not Grid)
                {
                    parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
                }

                if (parent is Grid grid)
                {
                    foreach (var child in grid.Children)
                    {
                        if (child is Popup popup)
                        {
                            popup.IsOpen = false;
                            break;
                        }
                    }
                }
            }
        }

    }
}
