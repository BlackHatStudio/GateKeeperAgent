// src/sync/syncPlan.ts
/**
 * Single source of truth for sync configuration.
 * Defines which tables are synced and in which direction.
 * All sync code must reference this allow-list; no other tables are processed.
 * 
 * Each entry specifies:
 * - sqlSchema/sqlTable: SQL Server identifiers (schema gk, PascalCase tables)
 * - pgSchema/pgTable: Postgres identifiers (schema public, quoted mixed-case or lowercase)
 */
export interface TableMapping {
  sqlSchema: string;
  sqlTable: string;
  pgSchema: string;
  pgTable: string; // Unquoted name (will be quoted in queries)
  columnMap?: Record<string, string>; // SQL column name -> PG column name mapping
  pkSql?: string; // SQL primary key column name
  pkPg?: string; // PG primary key column name
  updatedAtSql?: string; // SQL UpdatedAt column name
  updatedAtPg?: string; // PG UpdatedAt column name
  createdAtSql?: string; // SQL CreatedAt column name
  createdAtPg?: string; // PG CreatedAt column name
  valueTransforms?: Record<string, (value: any) => any>; // SQL column name -> transform function
}

export const SYNC_PLAN = {
  bidirectional: [
    { 
      sqlSchema: "gk", 
      sqlTable: "BadgeRequest",
      pgSchema: "public",
      pgTable: "BadgeRequest", // Will be quoted as "BadgeRequest"
      columnMap: {
        // RequestID is now the same in both databases (Postgres is source of truth)
        RequestID: "RequestID",
        // Shared business fields (same name in both)
        MotivaApproverID: "MotivaApproverID",
        requestStatus: "requestStatus",
        RequestType: "RequestType",
        JobStart: "JobStart",
        JobEnd: "JobEnd",
        JobDescription: "JobDescription",
        AfterHours: "AfterHours",
        ISNetStatus: "ISNetStatus",
        WorkDepartment: "WorkDepartment",
        companyID: "companyID",
        SubContractor: "SubContractor",
        created_at: "created_at",
        updated_at: "updated_at",
        facilityID: "facilityID",
        submitted_by_user_id: "submitted_by_user_id",
        last_modified_by: "last_modified_by",
        sync_version: "sync_version",
        // Sync telemetry fields (SQL -> PG remapping)
        synced_to_portal: "synced_to_secure",
        synced_to_portal_at: "synced_to_secure_at"
        // Note: portal_request_id and internal_request_id are no longer used (deprecated)
      },
      pkSql: "RequestID",
      pkPg: "RequestID",
      updatedAtSql: "updated_at",
      updatedAtPg: "updated_at",
      createdAtSql: "created_at",
      createdAtPg: "created_at",
      valueTransforms: {
        // Ensure requestStatus is lowercase (pending/approved/rejected) for Postgres check constraint
        requestStatus: (v: any) => {
          if (typeof v === 'string') {
            return v.toLowerCase();
          }
          return v;
        }
      }
    },
    { 
      sqlSchema: "gk", 
      sqlTable: "BadgeRequest_Contractor",
      pgSchema: "public",
      pgTable: "BadgeRequest_Contractor", // Will be quoted as "BadgeRequest_Contractor"
      columnMap: {
        // Primary key and identifiers
        id: "id",
        RequestID: "RequestID",
        ContractorID: "ContractorID",
        // Name fields
        lastName: "lastName",
        firstName: "firstName",
        contractorname: "contractorname",
        // Access and vehicle fields
        AccessTypeID: "AccessTypeID",
        vehicle_type: "vehicle_type",
        vehicle_color: "vehicle_color",
        vehicle_license_plate: "vehicle_license_plate",
        GateID: "GateID",
        // Processing fields
        processedDate: "processedDate",
        badgeProcessor: "badgeProcessor",
        badgeAction: "badgeAction",
        // Sync telemetry (no portal_id or internal_id)
        synced_to_portal: "synced_to_portal",
        synced_to_portal_at: "synced_to_portal_at",
        last_modified_by: "last_modified_by",
        sync_version: "sync_version",
        // Dates
        BadgeDeactivationDate: "BadgeDeactivationDate",
        created_at: "created_at",
        updated_at: "updated_at"
        // Note: portal_id and internal_id are NOT included
      },
      pkSql: "id",
      pkPg: "id", // Use id (PK) as conflict target
      updatedAtSql: "updated_at",
      updatedAtPg: "updated_at",
      createdAtSql: "created_at",
      createdAtPg: "created_at"
    },
  ],
  sqlToPgOnly: [
    { 
      sqlSchema: "gk", 
      sqlTable: "Company",
      pgSchema: "public",
      pgTable: "company", // Lowercase, no quotes needed
      columnMap: {
        CompanyID: "companyID",
        Name: "name",
        CreatedAt: "created_at",
        UpdatedAt: "updated_at"
      },
      pkSql: "CompanyID",
      pkPg: "companyID",
      updatedAtSql: "UpdatedAt",
      updatedAtPg: "updated_at"
    },
    { 
      sqlSchema: "gk", 
      sqlTable: "Contractor",
      pgSchema: "public",
      pgTable: "contractor",
      columnMap: {
        ContractorID: "contractorid",
        BadgeNum: "badgenum",
        LastName: "lastname",
        FirstName: "firstname",
        BadgeStatus: "badgestatus_old",
        BadgeType: "badgetype",
        companyID: "companyid",
        BackgroundDate: "backgrounddate",
        ISTC_BasicDate: "istc_basicdate",
        ISTC_PAMC09Date: "istc_pamc09date",
        CreatedAt: "createdat",
        UpdatedAt: "updatedat",
        deactivate: "deactivate"
        // Note: badgeAction, processedDate, badgeProcessor exist in SQL but not in PG (excluded)
        // Note: badgestatus exists in PG but not in SQL (excluded)
      },
      pkSql: "ContractorID",
      pkPg: "contractorid",
      updatedAtSql: "UpdatedAt",
      updatedAtPg: "updatedat",
      createdAtSql: "CreatedAt",
      createdAtPg: "createdat",
      valueTransforms: {
        companyID: (v: any) => (v === 0 ? null : v)
      }
    },
    { 
      sqlSchema: "gk", 
      sqlTable: "WorkDepartment",
      pgSchema: "public",
      pgTable: "work_department",
      columnMap: {
        WorkDepartmentID: "work_department_id",
        Name: "name",
        CreatedAt: "created_at",
        UpdatedAt: "updated_at"
      },
      pkSql: "WorkDepartmentID",
      pkPg: "work_department_id",
      updatedAtSql: "UpdatedAt",
      updatedAtPg: "updated_at",
      createdAtSql: "CreatedAt",
      createdAtPg: "created_at"
    },
    { 
      sqlSchema: "gk", 
      sqlTable: "Facility",
      pgSchema: "public",
      pgTable: "facility",
      columnMap: {
        FacilityID: "id",
        Name: "name",
        CreatedAt: "created_at",
        UpdatedAt: "updated_at"
        // Note: code is derived from FacilityID (set in post-map step)
      },
      pkSql: "FacilityID",
      pkPg: "id",
      updatedAtSql: "UpdatedAt",
      updatedAtPg: "updated_at",
      createdAtSql: "CreatedAt",
      createdAtPg: "created_at"
      // Note: code is derived from id in post-map step (see syncEngine.ts)
    },
    { 
      sqlSchema: "gk", 
      sqlTable: "AccessType",
      pgSchema: "public",
      pgTable: "access_type",
      columnMap: {
        AccessTypeID: "access_type_id",
        Name: "name",
        CreatedAt: "created_at",
        UpdatedAt: "updated_at"
      },
      pkSql: "AccessTypeID",
      pkPg: "access_type_id",
      updatedAtSql: "UpdatedAt",
      updatedAtPg: "updated_at",
      createdAtSql: "CreatedAt",
      createdAtPg: "created_at"
    },
    { 
      sqlSchema: "gk", 
      sqlTable: "Approver",
      pgSchema: "public",
      pgTable: "approver",
      columnMap: {
        ApproverID: "id", // Map to id (PK) for conflict target
        Approver: "name",
        ApproverEmail: "email",
        Status: "active",
        CreatedAt: "created_at",
        UpdatedAt: "updated_at",
        FacilityID: "facility_id"
        // Note: external_id is derived from ApproverID in post-map step
      },
      pkSql: "ApproverID",
      pkPg: "id", // Use id (PK) as conflict target
      updatedAtSql: "UpdatedAt",
      updatedAtPg: "updated_at",
      createdAtSql: "CreatedAt",
      createdAtPg: "created_at",
      valueTransforms: {
        Status: (v: any) => {
          // Transform Status -> active (boolean)
          if (typeof v === 'string') {
            return v.toLowerCase() === 'active';
          }
          return false;
        },
        FacilityID: (v: any) => {
          // Ensure FacilityID is bigint-compatible
          return v != null ? Number(v) : null;
        }
      }
    },
  ],
} as const;

