using System.Collections.Generic;

namespace UserPermissionSummaryApp.Models
{
    public class PermissionSet
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Label { get; set; }
        public string? Type { get; set; }
        public bool IsOwnedByProfile { get; set; }
        public string? ProfileName { get; set; }
    }

    public class ObjectPermission
    {
        public string? ParentName { get; set; }
        public string? ParentLabel { get; set; }
        public string? SObjectType { get; set; }
        public bool PermissionsCreate { get; set; }
        public bool PermissionsRead { get; set; }
        public bool PermissionsEdit { get; set; }
        public bool PermissionsDelete { get; set; }
        public bool PermissionsViewAllRecords { get; set; }
        public bool PermissionsModifyAllRecords { get; set; }
        public bool PermissionsViewAllFields { get; set; }
    }

    public class FieldPermission
    {
        public string? ParentName { get; set; }
        public string? SObjectType { get; set; }
        public string? FieldName { get; set; }
        public string? FieldLabel { get; set; }
        public bool PermissionsRead { get; set; }
        public bool PermissionsEdit { get; set; }
    }

    public class UserSummary
    {
        public string? Id { get; set; }
        public string? Username { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? ProfileId { get; set; }
        public string? ProfileName { get; set; }
        public string? UserRoleId { get; set; }
        public string? UserRoleName { get; set; }
    }

    public class EffectiveFeatureRow
    {
        public List<string>? FeatureGrantingPermissionSets { get; set;}
        public string? PermissionListAsString { 
            get {
                if (FeatureGrantingPermissionSets == null || FeatureGrantingPermissionSets.Count == 0)
                    return "No permission sets grant this feature.";
                else
                    return $"Granted by: {string.Join(", ", FeatureGrantingPermissionSets)}";
            }  
        }
        public string? FieldName { get; set; }
        public string? FieldLabel { get; set; }
        public bool Effective { get; set; }
    }

    public class EffectiveObjectRow
    {
        public List<string>? ObjectCreateGrantingPermissionSets = new List<string>();
        public string? ObjectCreateGrantingPermissionSetsAsString { 
            get {
                if (ObjectCreateGrantingPermissionSets == null || ObjectCreateGrantingPermissionSets.Count == 0)
                    return "No permission sets grant Create on this object.";
                else
                    return $"Granted by: {string.Join(", ", ObjectCreateGrantingPermissionSets)}";
            }  
        }
        public List<string>? ObjectReadGrantingPermissionSets = new List<string>();
        public string? ObjectReadGrantingPermissionSetsAsString { 
            get {
                if (ObjectReadGrantingPermissionSets == null || ObjectReadGrantingPermissionSets.Count == 0)
                    return "No permission sets grant Read on this object.";
                else
                    return $"Granted by: {string.Join(", ", ObjectReadGrantingPermissionSets)}";
            }  
        }
        public List<string>? ObjectEditGrantingPermissionSets = new List<string>();
        public string? ObjectEditGrantingPermissionSetsAsString { 
            get {
                if (ObjectEditGrantingPermissionSets == null || ObjectEditGrantingPermissionSets.Count == 0)
                    return "No permission sets grant Edit on this object.";
                else
                    return $"Granted by: {string.Join(", ", ObjectEditGrantingPermissionSets)}";
            }  
        }
        public List<string>? ObjectDeleteGrantingPermissionSets = new List<string>();
        public string? ObjectDeleteGrantingPermissionSetsAsString { 
            get {
                if (ObjectDeleteGrantingPermissionSets == null || ObjectDeleteGrantingPermissionSets.Count == 0)
                    return "No permission sets grant Delete on this object.";
                else
                    return $"Granted by: {string.Join(", ", ObjectDeleteGrantingPermissionSets)}";
            }  
        }
        public List<string>? ObjectViewAllGrantingPermissionSets = new List<string>();
        public string? ObjectViewAllGrantingPermissionSetsAsString { 
            get {
                if (ObjectViewAllGrantingPermissionSets == null || ObjectViewAllGrantingPermissionSets.Count == 0)
                    return "No permission sets grant View All on this object.";
                else
                    return $"Granted by: {string.Join(", ", ObjectViewAllGrantingPermissionSets)}";
            }  
        }
        public List<string>? ObjectModifyAllGrantingPermissionSets = new List<string>();
        public string? ObjectModifyAllGrantingPermissionSetsAsString { 
            get {
                if (ObjectModifyAllGrantingPermissionSets == null || ObjectModifyAllGrantingPermissionSets.Count == 0)
                    return "No permission sets grant Modify All on this object.";
                else
                    return $"Granted by: {string.Join(", ", ObjectModifyAllGrantingPermissionSets)}";
            }  
        }
        public List<string>? ObjectViewAllFieldsGrantingPermissionSets = new List<string>();
        public string? ObjectViewAllFieldsGrantingPermissionSetsAsString { 
            get {
                if (ObjectViewAllFieldsGrantingPermissionSets == null || ObjectViewAllFieldsGrantingPermissionSets.Count == 0)
                    return "No permission sets grant View All Fields on this object.";
                else
                    return $"Granted by: {string.Join(", ", ObjectViewAllFieldsGrantingPermissionSets)}";
            }  
        }
        public string? SObjectType { get; set; }
        public string? Label { get; set; }
        public bool PermissionsCreate { get; set; }
        public bool PermissionsRead { get; set; }
        public bool PermissionsEdit { get; set; }
        public bool PermissionsDelete { get; set; }
        public bool PermissionsViewAllRecords { get; set; }
        public bool PermissionsModifyAllRecords { get; set; }
        public bool PermissionsViewAllFields { get; set; }
    }

    public class EffectiveFieldRow
    {
        public List<string>? FieldReadGrantingPermissionSets = new List<string>();
        public string? FieldReadGrantingPermissionSetsAsString { 
            get {
                if (FieldReadGrantingPermissionSets == null || FieldReadGrantingPermissionSets.Count == 0)
                    return "No permission sets grant Read on this field.";
                else
                    return $"Granted by: {string.Join(", ", FieldReadGrantingPermissionSets)}";
            }  
        }
        public List<string>? FieldEditGrantingPermissionSets = new List<string>();
        public string? FieldEditGrantingPermissionSetsAsString { 
            get {
                if (FieldEditGrantingPermissionSets == null || FieldEditGrantingPermissionSets.Count == 0)
                    return "No permission sets grant Edit on this field.";
                else
                    return $"Granted by: {string.Join(", ", FieldEditGrantingPermissionSets)}";
            }  
        }
        public string? SObjectType { get; set; }
        public string? FieldName { get; set; }
        public string? FieldLabel { get; set; }
        public bool PermissionsRead { get; set; }
        public bool PermissionsEdit { get; set; }
    }
}