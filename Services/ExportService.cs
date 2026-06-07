using System;
using System.Linq;
using ClosedXML.Excel;
using System.Collections.Generic;

namespace UserPermissionSummaryApp.Services
{
    public static class ExportService
    {
        public static void ExportToFile(Models.UserSummary user, string instanceUrl, IEnumerable<Models.PermissionSet> permissionSets,
            IEnumerable<Models.ObjectPermission> objectPermissionsRaw, IEnumerable<Models.FieldPermission> fieldPermissionsRaw,
            IEnumerable<Models.EffectiveObjectRow> effectiveObjects, IEnumerable<Models.EffectiveFieldRow> effectiveFields,
            IEnumerable<Models.EffectiveFeatureRow> effectiveFeatures, string filePath)
        {
            using var wb = new XLWorkbook();

            // README sheet (first)
            var shtRead = wb.Worksheets.Add("README");
            shtRead.Cell(1,1).Value = "User Full Name"; shtRead.Cell(1,2).Value = user.FirstName + " " + user.LastName;
            shtRead.Cell(2,1).Value = "User Id"; shtRead.Cell(2,2).Value = user.Id;
            shtRead.Cell(3,1).Value = "Username"; shtRead.Cell(3,2).Value = user.Username;
            shtRead.Cell(4,1).Value = "Profile"; shtRead.Cell(4,2).Value = user.ProfileName;
            shtRead.Cell(5,1).Value = "User Role"; shtRead.Cell(5,2).Value = user.UserRoleName ?? "(none)";
            shtRead.Cell(6,1).Value = "Org URL"; shtRead.Cell(6,2).Value = instanceUrl;
            shtRead.Cell(7,1).Value = "Generated"; shtRead.Cell(7,2).Value = DateTime.UtcNow.ToString("u");
            shtRead.Cell(9,1).Value = "Tab"; shtRead.Cell(9,2).Value = "Description"; shtRead.Cell(9,3).Value = "Related Queries"; shtRead.Cell(9,4).Value = "Dependencies";
            shtRead.Row(9).Style.Font.SetBold();
            var rows = new[] { "EffectiveObjectPermissions", "EffectiveFieldPermissions", "EffectiveFeatures", "PermissionSets", "ObjectPermissions", "FieldPermissions" };
            int rr = 10;
            foreach (var name in rows)
            {
                var tabCell = shtRead.Cell(rr,1);
                tabCell.Value = name;
                tabCell.Style.Font.SetBold();
                tabCell.Style.Font.SetFontColor(XLColor.Blue);
                shtRead.Cell(rr,2).Value = "See " + name;
                rr++;
            }
            shtRead.SheetView.FreezeRows(9);

            // EffectiveObjectPermissions sheet
            var shtObj = wb.Worksheets.Add("EffectiveObjectPermissions");
            var headers = new[] { "SObjectType", "Create", "Read", "Edit", "Delete", "ViewAllRecords", "ModifyAllRecords", "ViewAllFields" };
            for (int i = 0; i < headers.Length; i++) shtObj.Cell(1, i + 1).Value = headers[i];
            shtObj.Row(1).Style.Font.SetBold();
            int r = 2;
            foreach (var eo in effectiveObjects)
            {
                shtObj.Cell(r, 1).Value = eo.SObjectType;
                //shtObj.Cell(r, 2).Value = eo.Label;
                shtObj.Cell(r, 2).Value = eo.PermissionsCreate;
                shtObj.Cell(r, 3).Value = eo.PermissionsRead;
                shtObj.Cell(r, 4).Value = eo.PermissionsEdit;
                shtObj.Cell(r, 5).Value = eo.PermissionsDelete;
                shtObj.Cell(r, 6).Value = eo.PermissionsViewAllRecords;
                shtObj.Cell(r, 7).Value = eo.PermissionsModifyAllRecords;
                shtObj.Cell(r, 8).Value = eo.PermissionsViewAllFields;
                r++;
            }
            shtObj.SheetView.FreezeRows(1);
            // apply static background based on boolean values
            for (int row = 2; row < r; row++)
            {
                for (int c = 2; c <= 8; c++)
                {
                    var cell = shtObj.Cell(row, c);
                    if (cell.GetValue<bool>()) cell.Style.Fill.SetBackgroundColor(XLColor.LightGreen);
                    else cell.Style.Fill.SetBackgroundColor(XLColor.LightGray);
                }
            }

            // EffectiveFieldPermissions sheet
            var shtField = wb.Worksheets.Add("EffectiveFieldPermissions");
            var fh = new[] { "SObjectType", "FieldName", "Read", "Edit" };
            for (int i = 0; i < fh.Length; i++) shtField.Cell(1, i + 1).Value = fh[i];
            shtField.Row(1).Style.Font.SetBold();
            r = 2;
            foreach (var ef in effectiveFields)
            {
                shtField.Cell(r,1).Value = ef.SObjectType;
                shtField.Cell(r,2).Value = ef.FieldName;
                //shtField.Cell(r,3).Value = ef.FieldLabel;
                shtField.Cell(r,3).Value = ef.PermissionsRead;
                shtField.Cell(r,4).Value = ef.PermissionsEdit;
                r++;
            }
            shtField.SheetView.FreezeRows(1);
            for (int row = 2; row < r; row++)
            {
                var readCell = shtField.Cell(row,3);
                var editCell = shtField.Cell(row,4);
                if (readCell.GetValue<bool>()) readCell.Style.Fill.SetBackgroundColor(XLColor.LightGreen); else readCell.Style.Fill.SetBackgroundColor(XLColor.LightGray);
                if (editCell.GetValue<bool>()) editCell.Style.Fill.SetBackgroundColor(XLColor.LightGreen); else editCell.Style.Fill.SetBackgroundColor(XLColor.LightGray);
            }

            // EffectiveFeatures worksheet
            var shtFeat = wb.Worksheets.Add("EffectiveFeatures");
            var ffh = new[] { "FieldName", "FieldLabel", "Effective" };
            for (int i = 0; i < ffh.Length; i++) shtFeat.Cell(1, i + 1).Value = ffh[i];
            shtFeat.Row(1).Style.Font.SetBold();
            r = 2;
            foreach (var ef in effectiveFeatures)
            {
                shtFeat.Cell(r,1).Value = ef.FieldName;
                shtFeat.Cell(r,2).Value = ef.FieldLabel;
                shtFeat.Cell(r,3).Value = ef.Effective;
                if (ef.Effective) shtFeat.Cell(r,3).Style.Fill.SetBackgroundColor(XLColor.LightGreen); else shtFeat.Cell(r,3).Style.Fill.SetBackgroundColor(XLColor.LightGray);
                r++;
            }
            shtFeat.SheetView.FreezeRows(1);

            // PermissionSets worksheet
            var shtPS = wb.Worksheets.Add("PermissionSets");
            var psh = new[] { "PermissionSet Name", "PermissionSet Label", "Type", "IsOwnedByProfile" };
            for (int i=0;i<psh.Length;i++) shtPS.Cell(1,i+1).Value = psh[i];
            shtPS.Row(1).Style.Font.SetBold();
            r = 2;
            foreach (var ps in permissionSets)
            {
                shtPS.Cell(r,1).Value = ps.Name;
                shtPS.Cell(r,2).Value = ps.Label;
                shtPS.Cell(r,3).Value = ps.Type;
                shtPS.Cell(r,4).Value = ps.IsOwnedByProfile;
                r++;
            }
            shtPS.SheetView.FreezeRows(1);

            // ObjectPermissions raw
            var shtObjRaw = wb.Worksheets.Add("ObjectPermissions");
            var orh = new[] { "PermissionSetName", "PermissionSetLabel", "SObjectType", "PermissionsCreate", "PermissionsRead", "PermissionsEdit", "PermissionsDelete", "PermissionsViewAllRecords" };
            for (int i=0;i<orh.Length;i++) shtObjRaw.Cell(1,i+1).Value = orh[i];
            shtObjRaw.Row(1).Style.Font.SetBold();
            r = 2;
            foreach (var op in objectPermissionsRaw)
            {
                shtObjRaw.Cell(r,1).Value = op.ParentName;
                shtObjRaw.Cell(r,2).Value = op.ParentLabel;
                shtObjRaw.Cell(r,3).Value = op.SObjectType;
                shtObjRaw.Cell(r,4).Value = op.PermissionsCreate;
                shtObjRaw.Cell(r,5).Value = op.PermissionsRead;
                shtObjRaw.Cell(r,6).Value = op.PermissionsEdit;
                shtObjRaw.Cell(r,7).Value = op.PermissionsDelete;
                shtObjRaw.Cell(r,8).Value = op.PermissionsViewAllRecords;
                r++;
            }
            shtObjRaw.SheetView.FreezeRows(1);
            for (int row = 2; row < r; row++)
            {
                for (int c = 4; c <= 8; c++)
                {
                    var cell = shtObjRaw.Cell(row, c);
                    if (cell.GetValue<bool>()) cell.Style.Fill.SetBackgroundColor(XLColor.LightGreen); else cell.Style.Fill.SetBackgroundColor(XLColor.LightGray);
                }
            }

            // FieldPermissions raw
            var shtFieldRaw = wb.Worksheets.Add("FieldPermissions");
            var frh = new[] { "PermissionSetName", "SObjectType", "FieldName", "PermissionsRead", "PermissionsEdit" };
            for (int i=0;i<frh.Length;i++) shtFieldRaw.Cell(1,i+1).Value = frh[i];
            shtFieldRaw.Row(1).Style.Font.SetBold();
            r = 2;
            foreach (var fp in fieldPermissionsRaw)
            {
                shtFieldRaw.Cell(r,1).Value = fp.ParentName;
                shtFieldRaw.Cell(r,2).Value = fp.SObjectType;
                shtFieldRaw.Cell(r,3).Value = fp.FieldName;
                shtFieldRaw.Cell(r,4).Value = fp.PermissionsRead;
                shtFieldRaw.Cell(r,5).Value = fp.PermissionsEdit;
                r++;
            }
            shtFieldRaw.SheetView.FreezeRows(1);
            for (int row = 2; row < r; row++)
            {
                var readCell = shtFieldRaw.Cell(row,4);
                var editCell = shtFieldRaw.Cell(row,5);
                if (readCell.GetValue<bool>()) readCell.Style.Fill.SetBackgroundColor(XLColor.LightGreen); else readCell.Style.Fill.SetBackgroundColor(XLColor.LightGray);
                if (editCell.GetValue<bool>()) editCell.Style.Fill.SetBackgroundColor(XLColor.LightGreen); else editCell.Style.Fill.SetBackgroundColor(XLColor.LightGray);
            }

            foreach (var worksheet in wb.Worksheets)
            {
                worksheet.Columns().AdjustToContents();
            }

            wb.SaveAs(filePath);
        }
    }
}
