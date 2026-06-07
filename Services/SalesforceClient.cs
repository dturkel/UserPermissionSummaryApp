using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using System.Linq;
using System.Windows;
using UserPermissionSummaryApp;
using Newtonsoft.Json.Linq;

namespace UserPermissionSummaryApp.Services
{
    // NOTE: This is a stub. OAuth login with WebView2 and cookie extraction will be implemented here.
    public class SalesforceClient
    {
        private readonly HttpClient _http;
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Generic.Dictionary<string,string>> _describeCache = new();

        public string ApiVersion { get; set; } = "v66.0";
        public Action<string>? QueryStatusCallback { get; set; }

        public SalesforceClient()
        {
            _http = new HttpClient();
        }

        public async Task<string?> AuthenticateWithWebViewAsync(string instanceUrl)
        {
            // Launch a WebView2 window for interactive login and extract the 'sid' cookie.
            try
            {
                var window = new LoginWindow(instanceUrl);
                var result = window.ShowDialog();
                if (result == true && !string.IsNullOrEmpty(window.Sid))
                {
                    return window.Sid;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Authentication failed: " + ex.Message);
            }

            return null;
        }

        public async Task<string> QueryAsync(string instanceUrl, string soql, string sid)
        {
            var apiBase = instanceUrl.TrimEnd('/') + $"/services/data/{ApiVersion}/query?q=" + Uri.EscapeDataString(soql);
            using var req = new HttpRequestMessage(HttpMethod.Get, apiBase);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sid);
            var resp = await _http.SendAsync(req);

            if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized || resp.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                throw new SalesforceAuthenticationException("Salesforce rejected the current session. Please reconnect and try again.");
            }

            if (!resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync();
                var message = $"Salesforce API request failed ({(int)resp.StatusCode} {resp.ReasonPhrase}).";
                if (!string.IsNullOrWhiteSpace(body)) message += " " + body;
                throw new InvalidOperationException(message);
            }

            return await resp.Content.ReadAsStringAsync();
        }

        public async Task<Newtonsoft.Json.Linq.JArray> QueryRecordsAsync(string instanceUrl, string soql, string sid, string description = "records")
        {
            QueryStatusCallback?.Invoke($"Querying {description}...");
            var json = await QueryAsync(instanceUrl, soql, sid);
            var obj = Newtonsoft.Json.Linq.JObject.Parse(json);
            var records = (Newtonsoft.Json.Linq.JArray)obj["records"] ?? new Newtonsoft.Json.Linq.JArray();
            QueryStatusCallback?.Invoke($"Retrieved {records.Count} {description}.");

            var done = obj["done"]?.ToObject<bool?>() ?? true;
            var nextRecordsUrl = obj["nextRecordsUrl"]?.ToString() ?? string.Empty;

            while (!done && !string.IsNullOrEmpty(nextRecordsUrl))
            {
                QueryStatusCallback?.Invoke($"Loading more {description}: {records.Count} records retrieved so far...");
                json = await QueryNextAsync(instanceUrl, nextRecordsUrl, sid, description);
                obj = Newtonsoft.Json.Linq.JObject.Parse(json);
                var nextRecords = (Newtonsoft.Json.Linq.JArray)obj["records"] ?? new Newtonsoft.Json.Linq.JArray();
                foreach (var rec in nextRecords)
                {
                    records.Add(rec);
                }

                QueryStatusCallback?.Invoke($"Retrieved {records.Count} {description}.");
                done = obj["done"]?.ToObject<bool?>() ?? true;
                nextRecordsUrl = obj["nextRecordsUrl"]?.ToString() ?? string.Empty;
            }

            return records;
        }

        private async Task<string> QueryNextAsync(string instanceUrl, string nextRecordsUrl, string sid, string description)
        {
            var url = nextRecordsUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || nextRecordsUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? nextRecordsUrl
                : instanceUrl.TrimEnd('/') + (nextRecordsUrl.StartsWith("/") ? nextRecordsUrl : "/" + nextRecordsUrl);

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sid);
            var resp = await _http.SendAsync(req);

            if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized || resp.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                throw new SalesforceAuthenticationException("Salesforce rejected the current session. Please reconnect and try again.");
            }

            if (!resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync();
                var message = $"Salesforce API request failed ({(int)resp.StatusCode} {resp.ReasonPhrase}).";
                if (!string.IsNullOrWhiteSpace(body)) message += " " + body;
                throw new InvalidOperationException(message);
            }

            return await resp.Content.ReadAsStringAsync();
        }

        public async Task<Models.UserSummary?> GetUserByUsernameAsync(string instanceUrl, string sid, string username)
        {
            var soql = $"SELECT Id, Username, FirstName, LastName, ProfileId, Profile.Name, UserRoleId, UserRole.Name FROM User WHERE Username = '{username.Replace("'","''")}' LIMIT 1";
            var records = await QueryRecordsAsync(instanceUrl, soql, sid, "user summary records");
            if (records.Count == 0) return null;
            var r = records[0];
            return new Models.UserSummary
            {
                Id = r["Id"]?.ToString() ?? "",
                Username = r["Username"]?.ToString() ?? "",
                FirstName = r["FirstName"]?.ToString() ?? "",
                LastName = r["LastName"]?.ToString() ?? "",
                ProfileId = r["ProfileId"]?.ToString() ?? "",
                ProfileName = r["Profile"]?[(string)"Name"]?.ToString() ?? "",
                UserRoleId = (string)r["UserRoleId"] ?? "",
                UserRoleName = (r["UserRole"] as JObject)?["Name"]?.ToString() ?? ""
            };
        }

        public async Task<Models.UserSummary?> GetUserByIdAsync(string instanceUrl, string sid, string id)
        {
            var soql = $"SELECT Id, Username, FirstName, LastName, ProfileId, Profile.Name, UserRoleId, UserRole.Name FROM User WHERE Id = '{id.Replace("'","''")}' LIMIT 1";
            var records = await QueryRecordsAsync(instanceUrl, soql, sid, "user summary records");
            if (records.Count == 0) return null;
            var r = records[0];
            return new Models.UserSummary
            {
                Id = r["Id"]?.ToString() ?? "",
                Username = r["Username"]?.ToString() ?? "",
                FirstName = r["FirstName"]?.ToString() ?? "",
                LastName = r["LastName"]?.ToString() ?? "",
                ProfileId = r["ProfileId"]?.ToString() ?? "",
                ProfileName = r["Profile"]?[(string)"Name"]?.ToString() ?? "",
                UserRoleId = (string)r["UserRoleId"] ?? "",
                UserRoleName = (r["UserRole"] as JObject)?["Name"]?.ToString() ?? ""
            };
        }

        public async Task<System.Collections.Generic.List<Models.PermissionSet>> GetAssignedPermissionSetsAsync(string instanceUrl, string sid, string userId)
        {
            var soql = $@"SELECT PermissionSetId, PermissionSet.Name, PermissionSet.Label, PermissionSet.Type, PermissionSet.IsOwnedByProfile, PermissionSet.Id
                          FROM PermissionSetAssignment WHERE AssigneeId = '{userId}'";
            var records = await QueryRecordsAsync(instanceUrl, soql, sid, "assigned permission set records");
            var list = new System.Collections.Generic.List<Models.PermissionSet>();
            foreach (var r in records)
            {
                var ps = r["PermissionSet"];
                if (ps == null) continue;
                list.Add(new Models.PermissionSet
                {
                    Id = ps["Id"]?.ToString() ?? "",
                    Name = ps["Name"]?.ToString() ?? "",
                    Label = ps["Label"]?.ToString() ?? "",
                    Type = ps["Type"]?.ToString() ?? "",
                    IsOwnedByProfile = (bool?)(ps["IsOwnedByProfile"] ?? false) ?? false,
                });
            }
            return list;
        }

        public async Task<Models.PermissionSet?> GetPermissionSetByProfileIdAsync(string instanceUrl, string sid, string profileId)
        {
            var name = "X" + profileId;
            var soql = $"SELECT Id, Name, Label, Type, IsOwnedByProfile FROM PermissionSet WHERE Name = '{name}' LIMIT 1";
            var records = await QueryRecordsAsync(instanceUrl, soql, sid, "profile permission set records");
            if (records.Count == 0) return null;
            var r = records[0];
            return new Models.PermissionSet
            {
                Id = r["Id"]?.ToString() ?? "",
                Name = r["Name"]?.ToString() ?? "",
                Label = r["Label"]?.ToString() ?? "",
                Type = r["Type"]?.ToString() ?? "",
                IsOwnedByProfile = (bool?)(r["IsOwnedByProfile"] ?? false) ?? false,
            };
        }

        public async Task<System.Collections.Generic.List<Models.ObjectPermission>> GetObjectPermissionsForParentsAsync(string instanceUrl, string sid, System.Collections.Generic.IEnumerable<string?> parentNames)
        {
            var namesList = string.Join(",", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(parentNames, n => !string.IsNullOrEmpty(n)), n => "'" + n!.Replace("'","''") + "'"));
            var soql = $"SELECT Parent.Label, Parent.Name, SObjectType, PermissionsRead, PermissionsCreate, PermissionsEdit, PermissionsDelete, PermissionsViewAllRecords, PermissionsModifyAllRecords, PermissionsViewAllFields FROM ObjectPermissions WHERE Parent.Name IN ({namesList}) ORDER BY Parent.Label, SObjectType";
            var records = await QueryRecordsAsync(instanceUrl, soql, sid, "object permissions records");
            var list = new System.Collections.Generic.List<Models.ObjectPermission>();
            //var parentDict = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in records)
            {
                list.Add(new Models.ObjectPermission
                {
                    ParentLabel = r["Parent"]?["Label"]?.ToString() ?? "",
                    ParentName = r["Parent"]?["Name"]?.ToString() ?? "",
                    SObjectType = r["SobjectType"]?.ToString() ?? "",
                    PermissionsRead = (bool?)(r["PermissionsRead"] ?? false) ?? false,
                    PermissionsCreate = (bool?)(r["PermissionsCreate"] ?? false) ?? false,
                    PermissionsEdit = (bool?)(r["PermissionsEdit"] ?? false) ?? false,
                    PermissionsDelete = (bool?)(r["PermissionsDelete"] ?? false) ?? false,
                    PermissionsViewAllRecords = (bool?)(r["PermissionsViewAllRecords"] ?? false) ?? false,
                    PermissionsModifyAllRecords = (bool?)(r["PermissionsModifyAllRecords"] ?? false) ?? false,
                    PermissionsViewAllFields = (bool?)(r["PermissionsViewAllFields"] ?? false) ?? false,
                });
            }
            return list;
        }

        public async Task<System.Collections.Generic.List<Models.FieldPermission>> GetFieldPermissionsForParentsAsync(string instanceUrl, string sid, System.Collections.Generic.IEnumerable<string?> parentNames)
        {
            var namesList = string.Join(",", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(parentNames, n => !string.IsNullOrEmpty(n)), n => "'" + n!.Replace("'","''") + "'"));
            var soql = $"SELECT Parent.Name, SObjectType, Field, PermissionsRead, PermissionsEdit FROM FieldPermissions WHERE Parent.Name IN ({namesList}) ORDER BY Parent.Name, SObjectType, Field";
            var records = await QueryRecordsAsync(instanceUrl, soql, sid, "field permissions records");
            var list = new System.Collections.Generic.List<Models.FieldPermission>();
            foreach (var r in records)
            {
                list.Add(new Models.FieldPermission
                {
                    ParentName = r["Parent"]?["Name"]?.ToString() ?? "",
                    SObjectType = r["SobjectType"]?.ToString() ?? "",
                    FieldName = r["Field"]?.ToString() ?? "",
                    FieldLabel = "", // label not directly available here
                    PermissionsRead = (bool?)(r["PermissionsRead"] ?? false) ?? false,
                    PermissionsEdit = (bool?)(r["PermissionsEdit"] ?? false) ?? false,
                });
            }
            return list;
        }


        public async Task<System.Collections.Generic.List<(string Name, string Label)>> DescribePermissionSetBooleanFieldsAsync(string instanceUrl, string sid)
        {
            var url = instanceUrl.TrimEnd('/') + $"/services/data/{ApiVersion}/sobjects/PermissionSet/describe";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sid);
            var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync();
            var obj = Newtonsoft.Json.Linq.JObject.Parse(json);
            var fields = (Newtonsoft.Json.Linq.JArray)obj["fields"];
            var results = new System.Collections.Generic.List<(string, string)>();
            foreach (var f in fields)
            {
                var name = f["name"]?.ToString() ?? "";
                var label = f["label"]?.ToString() ?? "";
                var type = f["type"]?.ToString() ?? "";
                if (!string.IsNullOrEmpty(name) && name.StartsWith("Permissions", StringComparison.OrdinalIgnoreCase) && string.Equals(type, "boolean", StringComparison.OrdinalIgnoreCase))
                {
                    results.Add((name, label));
                }
            }
            return results;
        }

        public async Task<System.Collections.Generic.List<Newtonsoft.Json.Linq.JObject>> GetPermissionSetRecordsByNamesAsync(string instanceUrl, string sid, System.Collections.Generic.IEnumerable<string?> names, System.Collections.Generic.IEnumerable<string> fields)
        {
            var namesList = string.Join(",", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(names, n => !string.IsNullOrEmpty(n)), n => "'" + n!.Replace("'","''") + "'"));
            var selectFields = System.Linq.Enumerable.Any(fields) ? ", " + string.Join(",", fields) : "";
            var soql = $"SELECT Id, Name, Label{selectFields} FROM PermissionSet WHERE Name IN ({namesList})";
            var records = await QueryRecordsAsync(instanceUrl, soql, sid, "permission set records");
            var list = new System.Collections.Generic.List<Newtonsoft.Json.Linq.JObject>();
            foreach (var r in records)
            {
                list.Add((Newtonsoft.Json.Linq.JObject)r);
            }
            return list;
        }

        public async Task<System.Collections.Generic.Dictionary<string,string>> GetFieldLabelsForSObjectsAsync(string instanceUrl, string sid, System.Collections.Generic.IEnumerable<string> sobjectTypes)
        {
            var result = new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in sobjectTypes.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (_describeCache.TryGetValue(s, out var cached))
                {
                    foreach (var kv in cached) result[s + "." + kv.Key] = kv.Value;
                    continue;
                }

                try
                {
                    var url = instanceUrl.TrimEnd('/') + $"/services/data/{ApiVersion}/sobjects/{s}/describe";
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sid);
                    var resp = await _http.SendAsync(req);
                    if (!resp.IsSuccessStatusCode) continue;
                    var json = await resp.Content.ReadAsStringAsync();
                    var obj = Newtonsoft.Json.Linq.JObject.Parse(json);
                    var fields = (Newtonsoft.Json.Linq.JArray)obj["fields"];
                    var map = new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var f in fields)
                    {
                        var name = f["name"]?.ToString() ?? "";
                        var label = f["label"]?.ToString() ?? "";
                        if (!string.IsNullOrEmpty(name)) map[name] = label;
                        if (!string.IsNullOrEmpty(name) && !result.ContainsKey(s + "." + name)) result[s + "." + name] = label;
                    }
                    _describeCache[s] = map;
                }
                catch { }
            }
            return result;
        }
    }

    public class SalesforceAuthenticationException : Exception
    {
        public SalesforceAuthenticationException(string message) : base(message)
        {
        }
    }
}
