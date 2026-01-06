using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace GateKeeperAgent
{
    public class MappingDocumentGenerator
    {
        public static void GenerateMappingComparisonDocument(string outputPath)
        {
            using var wordDocument = WordprocessingDocument.Create(outputPath, WordprocessingDocumentType.Document);
            var mainPart = wordDocument.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());

            // Title
            var titlePara = body.AppendChild(new Paragraph());
            var titleRun = titlePara.AppendChild(new Run());
            titleRun.AppendChild(new RunProperties(new Bold(), new FontSize { Val = "28" }));
            titleRun.AppendChild(new Text("GateKeeper Agent Field Mapping Comparison"));
            
            body.AppendChild(new Paragraph(new Run(new Text($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}"))));
            body.AppendChild(new Paragraph());
            
            var subtitlePara = body.AppendChild(new Paragraph());
            var subtitleRun = subtitlePara.AppendChild(new Run());
            subtitleRun.AppendChild(new RunProperties(new Italic(), new FontSize { Val = "18" }));
            subtitleRun.AppendChild(new Text("CSV Specification vs Actual Code Implementation"));
            body.AppendChild(new Paragraph());

            // Section 1: Lookup Tables
            AddSectionHeader(body, "LOOKUP TABLES SYNC (SQL Server → PostgreSQL)");

            // Company Mapping
            AddMappingComparison(body, "COMPANY SYNC", new List<FieldMapping>
            {
                new FieldMapping 
                { 
                    SqlServerField = "CompanyID", 
                    CsvPostgresField = "company_id", 
                    ActualPostgresField = "company_id", 
                    Status = "✅ MATCH",
                    Notes = "Fixed to match CSV specification"
                },
                new FieldMapping 
                { 
                    SqlServerField = "Name", 
                    CsvPostgresField = "name", 
                    ActualPostgresField = "name", 
                    Status = "✅ MATCH"
                }
            });

            // Contractor Mapping
            AddMappingComparison(body, "CONTRACTOR SYNC", new List<FieldMapping>
            {
                new FieldMapping { SqlServerField = "ContractorID", CsvPostgresField = "contractorid", ActualPostgresField = "contractorid", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "LastName", CsvPostgresField = "lastname", ActualPostgresField = "lastname", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "FirstName", CsvPostgresField = "firstname", ActualPostgresField = "firstname", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "BadgeNum", CsvPostgresField = "badgenum", ActualPostgresField = "badgenum", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "BadgeStatus", CsvPostgresField = "badgestatus", ActualPostgresField = "badgestatus", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "BadgeType", CsvPostgresField = "badgetype", ActualPostgresField = "badgetype", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "companyID", CsvPostgresField = "companyid", ActualPostgresField = "company_id", Status = "⚠️ UPDATED", Notes = "Updated to company_id to match company table PK (CSV says companyid but FK must match referenced column)" },
                new FieldMapping { SqlServerField = "BackgroundDate", CsvPostgresField = "backgrounddate", ActualPostgresField = "backgrounddate", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "ISTC_BasicDate", CsvPostgresField = "istc_basicdate", ActualPostgresField = "istc_basicdate", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "ISTC_PAMC09Date", CsvPostgresField = "istc_pamc09date", ActualPostgresField = "istc_pamc09date", Status = "✅ MATCH" }
            });

            // Other lookup tables (all match)
            AddMappingComparison(body, "ACCESS TYPE SYNC", new List<FieldMapping>
            {
                new FieldMapping { SqlServerField = "AccessTypeID", CsvPostgresField = "access_type_id", ActualPostgresField = "access_type_id", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "Name", CsvPostgresField = "name", ActualPostgresField = "name", Status = "✅ MATCH" }
            });

            AddMappingComparison(body, "GATE SYNC", new List<FieldMapping>
            {
                new FieldMapping { SqlServerField = "GateID", CsvPostgresField = "gate_id", ActualPostgresField = "gate_id", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "Name", CsvPostgresField = "name", ActualPostgresField = "name", Status = "✅ MATCH" }
            });

            AddMappingComparison(body, "FACILITY SYNC", new List<FieldMapping>
            {
                new FieldMapping { SqlServerField = "FacilityID", CsvPostgresField = "id", ActualPostgresField = "id", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "FacilityID", CsvPostgresField = "code", ActualPostgresField = "code", Status = "✅ MATCH", Notes = "FacilityID converted to string for code field" },
                new FieldMapping { SqlServerField = "Name", CsvPostgresField = "name", ActualPostgresField = "name", Status = "✅ MATCH" }
            });

            AddMappingComparison(body, "WORK DEPARTMENT SYNC", new List<FieldMapping>
            {
                new FieldMapping { SqlServerField = "WorkDepartmentID", CsvPostgresField = "work_department_id", ActualPostgresField = "work_department_id", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "Name", CsvPostgresField = "name", ActualPostgresField = "name", Status = "✅ MATCH" }
            });

            AddMappingComparison(body, "IS NET STATUS SYNC", new List<FieldMapping>
            {
                new FieldMapping { SqlServerField = "IsNetStatusID", CsvPostgresField = "is_net_status_id", ActualPostgresField = "is_net_status_id", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "Color", CsvPostgresField = "color", ActualPostgresField = "color", Status = "✅ MATCH" }
            });

            AddMappingComparison(body, "APPROVER SYNC", new List<FieldMapping>
            {
                new FieldMapping { SqlServerField = "ApproverID", CsvPostgresField = "ApproverID", ActualPostgresField = "\"ApproverID\"", Status = "✅ MATCH", Notes = "PascalCase with quotes" },
                new FieldMapping { SqlServerField = "LastName", CsvPostgresField = "LastName", ActualPostgresField = "\"LastName\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "FirstName", CsvPostgresField = "FirstName", ActualPostgresField = "\"FirstName\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "Approver", CsvPostgresField = "Approver", ActualPostgresField = "\"Approver\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "Title", CsvPostgresField = "Title", ActualPostgresField = "\"Title\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "Department", CsvPostgresField = "Department", ActualPostgresField = "\"Department\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "Notes", CsvPostgresField = "Notes", ActualPostgresField = "\"Notes\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "ApproverEmail", CsvPostgresField = "ApproverEmail", ActualPostgresField = "\"ApproverEmail\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "Status", CsvPostgresField = "Status", ActualPostgresField = "\"Status\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "CreatedAt", CsvPostgresField = "CreatedAt", ActualPostgresField = "\"CreatedAt\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "UpdatedAt", CsvPostgresField = "UpdatedAt", ActualPostgresField = "\"UpdatedAt\"", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "FacilityID", CsvPostgresField = "FacilityID", ActualPostgresField = "\"FacilityID\"", Status = "✅ MATCH" }
            });

            body.AppendChild(new Paragraph());

            // Section 2: BadgeRequest Bidirectional Sync
            AddSectionHeader(body, "BADGEREQUEST BIDIRECTIONAL SYNC");

            AddMappingComparison(body, "BADGEREQUEST (PostgreSQL ↔ SQL Server)", new List<FieldMapping>
            {
                new FieldMapping { SqlServerField = "RequestID", CsvPostgresField = "RequestID", ActualPostgresField = "RequestID", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "MotivaApproverID", CsvPostgresField = "MotivaApproverID", ActualPostgresField = "MotivaApproverID", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "requestStatus", CsvPostgresField = "requestStatus", ActualPostgresField = "requestStatus", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "RequestType", CsvPostgresField = "RequestType", ActualPostgresField = "RequestType", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "JobStart", CsvPostgresField = "JobStart", ActualPostgresField = "JobStart", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "JobEnd", CsvPostgresField = "JobEnd", ActualPostgresField = "JobEnd", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "JobDescription", CsvPostgresField = "JobDescription", ActualPostgresField = "JobDescription", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "AfterHours", CsvPostgresField = "AfterHours", ActualPostgresField = "AfterHours", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "ISNetStatus", CsvPostgresField = "ISNetStatus", ActualPostgresField = "ISNetStatus", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "WorkDepartment", CsvPostgresField = "WorkDepartment", ActualPostgresField = "WorkDepartment", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "companyID", CsvPostgresField = "companyID", ActualPostgresField = "companyID", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "SubContractor", CsvPostgresField = "SubContractor", ActualPostgresField = "SubContractor", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "created_at", CsvPostgresField = "created_at", ActualPostgresField = "created_at", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "updated_at", CsvPostgresField = "updated_at", ActualPostgresField = "updated_at", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "facilityID", CsvPostgresField = "facilityID", ActualPostgresField = "facilityID", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "submitted_by_user_id", CsvPostgresField = "submitted_by_user_id", ActualPostgresField = "submitted_by_user_id", Status = "✅ MATCH" },
                new FieldMapping 
                { 
                    SqlServerField = "synced_to_portal", 
                    CsvPostgresField = "synced_to_secure", 
                    ActualPostgresField = "synced_to_secure", 
                    Status = "✅ MATCH",
                    Notes = "Field name differs: PostgreSQL uses synced_to_secure, SQL Server uses synced_to_portal"
                },
                new FieldMapping 
                { 
                    SqlServerField = "synced_to_portal_at", 
                    CsvPostgresField = "synced_to_secure_at", 
                    ActualPostgresField = "synced_to_secure_at", 
                    Status = "✅ MATCH",
                    Notes = "Field name differs: PostgreSQL uses synced_to_secure_at, SQL Server uses synced_to_portal_at"
                },
                new FieldMapping { SqlServerField = "internal_request_id", CsvPostgresField = "internal_request_id", ActualPostgresField = "internal_request_id", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "last_modified_by", CsvPostgresField = "last_modified_by", ActualPostgresField = "last_modified_by", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "sync_version", CsvPostgresField = "sync_version", ActualPostgresField = "sync_version", Status = "✅ MATCH" }
            });

            // Section 3: BadgeRequest_Contractor Bidirectional Sync
            AddSectionHeader(body, "BADGEREQUEST_CONTRACTOR BIDIRECTIONAL SYNC");

            AddMappingComparison(body, "BADGEREQUEST_CONTRACTOR (PostgreSQL ↔ SQL Server)", new List<FieldMapping>
            {
                new FieldMapping { SqlServerField = "id", CsvPostgresField = "id", ActualPostgresField = "id", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "RequestID", CsvPostgresField = "RequestID", ActualPostgresField = "RequestID", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "ContractorID", CsvPostgresField = "ContractorID", ActualPostgresField = "ContractorID", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "lastName", CsvPostgresField = "lastName", ActualPostgresField = "lastName", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "firstName", CsvPostgresField = "firstName", ActualPostgresField = "firstName", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "contractorname", CsvPostgresField = "contractorname", ActualPostgresField = "contractorname", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "AccessTypeID", CsvPostgresField = "AccessTypeID", ActualPostgresField = "AccessTypeID", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "vehicle_type", CsvPostgresField = "vehicle_type", ActualPostgresField = "vehicle_type", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "vehicle_color", CsvPostgresField = "vehicle_color", ActualPostgresField = "vehicle_color", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "vehicle_license_plate", CsvPostgresField = "vehicle_license_plate", ActualPostgresField = "vehicle_license_plate", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "GateID", CsvPostgresField = "GateID", ActualPostgresField = "GateID", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "created_at", CsvPostgresField = "created_at", ActualPostgresField = "created_at", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "updated_at", CsvPostgresField = "updated_at", ActualPostgresField = "updated_at", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "processedDate", CsvPostgresField = "processedDate", ActualPostgresField = "processedDate", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "badgeProcessor", CsvPostgresField = "badgeProcessor", ActualPostgresField = "badgeProcessor", Status = "✅ MATCH" },
                new FieldMapping { SqlServerField = "badgeAction", CsvPostgresField = "badgeAction", ActualPostgresField = "badgeAction", Status = "✅ MATCH" }
            });

            // Summary Section
            body.AppendChild(new Paragraph());
            AddSectionHeader(body, "SUMMARY OF DISCREPANCIES");

            var summaryPara = body.AppendChild(new Paragraph());
            summaryPara.AppendChild(new Run(new RunProperties(new Bold(), new FontSize { Val = "16" }), new Text("Critical Discrepancies Found:")));
            body.AppendChild(new Paragraph());

            var discrepancyTable = CreateTable(body, new[] { "Table", "CSV Field Name", "Actual Code Field Name", "Status", "Notes" });
            AddTableRow(discrepancyTable, new string[] 
            { 
                "company", 
                "company_id", 
                "company_id", 
                "✅ FIXED",
                "Code updated to match CSV specification"
            });
            AddTableRow(discrepancyTable, new string[] 
            { 
                "contractor", 
                "companyid", 
                "company_id", 
                "⚠️ UPDATED",
                "Updated to company_id to match company table PK (FK column must match referenced column name)"
            });

            body.AppendChild(new Paragraph());
            var notePara = body.AppendChild(new Paragraph());
            notePara.AppendChild(new Run(new RunProperties(new Italic()), new Text("Note: Company table discrepancy has been fixed. Contractor table FK column updated to match company table PK (company_id). All other mappings match the CSV specification exactly.")));

            mainPart.Document.Save();
        }

        private static void AddSectionHeader(Body body, string title)
        {
            var para = body.AppendChild(new Paragraph());
            para.AppendChild(new Run(new RunProperties(new Bold(), new FontSize { Val = "20" }), new Text(title)));
            body.AppendChild(new Paragraph());
        }

        private static void AddMappingComparison(Body body, string tableName, List<FieldMapping> mappings)
        {
            var headerPara = body.AppendChild(new Paragraph());
            headerPara.AppendChild(new Run(new RunProperties(new Bold(), new FontSize { Val = "16" }), new Text(tableName)));
            body.AppendChild(new Paragraph());

            var table = CreateTable(body, new[] { "SQL Server Field", "CSV PostgreSQL Field", "Actual Code PostgreSQL Field", "Status", "Notes" });
            
            foreach (var mapping in mappings)
            {
                AddTableRow(table, new string[]
                {
                    mapping.SqlServerField,
                    mapping.CsvPostgresField,
                    mapping.ActualPostgresField,
                    mapping.Status,
                    mapping.Notes ?? ""
                });
            }

            body.AppendChild(new Paragraph());
        }

        private static Table CreateTable(Body body, string[] headers)
        {
            var table = body.AppendChild(new Table());
            var tableProperties = new TableProperties(
                new TableBorders(
                    new TopBorder { Val = new EnumValue<BorderValues>(BorderValues.Single), Size = 4 },
                    new BottomBorder { Val = new EnumValue<BorderValues>(BorderValues.Single), Size = 4 },
                    new LeftBorder { Val = new EnumValue<BorderValues>(BorderValues.Single), Size = 4 },
                    new RightBorder { Val = new EnumValue<BorderValues>(BorderValues.Single), Size = 4 },
                    new InsideHorizontalBorder { Val = new EnumValue<BorderValues>(BorderValues.Single), Size = 4 },
                    new InsideVerticalBorder { Val = new EnumValue<BorderValues>(BorderValues.Single), Size = 4 }
                )
            );
            table.AppendChild(tableProperties);

            var headerRow = table.AppendChild(new TableRow());
            foreach (var header in headers)
            {
                var cell = headerRow.AppendChild(new TableCell());
                cell.AppendChild(new Paragraph(new Run(new RunProperties(new Bold()), new Text(header))));
            }

            return table;
        }

        private static void AddTableRow(Table table, string[] values)
        {
            var row = table.AppendChild(new TableRow());
            foreach (var value in values)
            {
                var cell = row.AppendChild(new TableCell());
                cell.AppendChild(new Paragraph(new Run(new Text(value ?? ""))));
            }
        }
    }

    public class FieldMapping
    {
        public string SqlServerField { get; set; } = string.Empty;
        public string CsvPostgresField { get; set; } = string.Empty;
        public string ActualPostgresField { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? Notes { get; set; }
    }
}
