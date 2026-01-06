# GateKeeper Agent Field Mapping Documentation

This document provides a comprehensive visual mapping of all fields synced between PostgreSQL (Portal) and SQL Server (Secure) databases.

## Sync Direction Overview

1. **SQL Server → PostgreSQL** (Lookup Tables & Approvers) - One-way sync
   - Contractors, Companies, AccessTypes, Gates, Facilities, WorkDepartments, IsNetStatuses, Approvers

2. **PostgreSQL → SQL Server** (Job Requests) - Forward sync
   - BadgeRequest → JobRequest
   - BadgeRequest_Contractor → JobRequestContractor
   - BadgeRequest_Contractor.GateID → JobRequestContractorGate

3. **SQL Server → PostgreSQL** (Job Requests) - Reverse sync (Bidirectional)
   - JobRequest → BadgeRequest (all fields, timestamp-based conflict resolution)
   - JobRequestContractor → BadgeRequest_Contractor (dates/notes update parent BadgeRequest)
   - JobRequestContractorGate → BadgeRequest_Contractor.GateID

---

## 1. CONTRACTOR Sync (SQL Server → PostgreSQL)

**Source:** `gk.Contractor` (SQL Server)  
**Target:** `contractor` (PostgreSQL)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| ContractorID | contractorid | bigint | Primary Key |
| LastName | lastname | varchar/text | |
| FirstName | firstname | varchar/text | |
| BadgeNum | badgenum | varchar/text | |
| BadgeStatus | badgestatus | bigint | FK to badge_status table (validated) |
| BadgeType | badgetype | varchar/text | |
| companyID | companyid | bigint | FK to company table |
| BackgroundDate | backgrounddate | date/timestamp | |
| ISTC_BasicDate | istc_basicdate | date/timestamp | |
| ISTC_PAMC09Date | istc_pamc09date | date/timestamp | |
| *(auto)* | updatedat | timestamptz | Auto-set on conflict |

**Code Location:** `PostgresRepository.cs:335-466`

---

## 2. COMPANY Sync (SQL Server → PostgreSQL)

**Source:** `gk.Company` (SQL Server)  
**Target:** `company` (PostgreSQL)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| CompanyID | company_id | bigint | Primary Key |
| Name | name | varchar/text | |
| *(auto)* | updated_at | timestamptz | Auto-set on conflict |

**Code Location:** `PostgresRepository.cs:468-479`

---

## 3. ACCESS TYPE Sync (SQL Server → PostgreSQL)

**Source:** `gk.AccessType` (SQL Server)  
**Target:** `access_type` (PostgreSQL)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| AccessTypeID | access_type_id | bigint | Primary Key |
| Name | name | varchar/text | |
| *(auto)* | updated_at | timestamptz | Auto-set on conflict |

**Code Location:** `PostgresRepository.cs:481-492`

---

## 4. GATE Sync (SQL Server → PostgreSQL)

**Source:** `gk.Gate` (SQL Server)  
**Target:** `gate` (PostgreSQL)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| GateID | gate_id | bigint | Primary Key |
| Name | name | varchar/text | |
| *(auto)* | updated_at | timestamptz | Auto-set on conflict |

**Code Location:** `PostgresRepository.cs:494-505`

---

## 5. FACILITY Sync (SQL Server → PostgreSQL)

**Source:** `gk.Facility` (SQL Server)  
**Target:** `facility` (PostgreSQL)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| FacilityID | id | bigint | Primary Key |
| FacilityID | code | text | Converted to string (for compatibility) |
| Name | name | varchar/text | |
| *(auto)* | updated_at | timestamptz | Auto-set on conflict |

**Special Mapping:** `FacilityID` maps to both `id` (PK) and `code` (as string)

**Code Location:** `PostgresRepository.cs:507-528`

---

## 6. WORK DEPARTMENT Sync (SQL Server → PostgreSQL)

**Source:** `gk.WorkDepartment` (SQL Server)  
**Target:** `work_department` (PostgreSQL)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| WorkDepartmentID | work_department_id | bigint | Primary Key |
| Name | name | varchar/text | |
| *(auto)* | updated_at | timestamptz | Auto-set on conflict |

**Code Location:** `PostgresRepository.cs:530-541`

---

## 7. IS NET STATUS Sync (SQL Server → PostgreSQL)

**Source:** `gk.IsNetStatus` (SQL Server)  
**Target:** `is_net_status` (PostgreSQL)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| IsNetStatusID | is_net_status_id | bigint | Primary Key |
| Color | color | varchar/text | |
| *(auto)* | updated_at | timestamptz | Auto-set on conflict |

**Code Location:** `PostgresRepository.cs:543-554`

---

## 8. APPROVER Sync (SQL Server → PostgreSQL)

**Source:** `gk.Approver` (SQL Server)  
**Target:** `public.Approver` (PostgreSQL)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| ApproverID | ApproverID | bigint | Primary Key (PascalCase) |
| LastName | LastName | varchar(100) | NOT NULL (defaults to "") |
| FirstName | FirstName | varchar(100) | NOT NULL (defaults to "") |
| Approver | Approver | varchar(202) | NOT NULL (defaults to "") |
| Title | Title | varchar(100) | NULL |
| Department | Department | varchar(100) | NULL |
| Notes | Notes | text | NULL |
| ApproverEmail | ApproverEmail | varchar(255) | NULL |
| Status | Status | varchar(50) | NULL |
| CreatedAt | CreatedAt | timestamptz | NOT NULL (defaults to UtcNow if null) |
| UpdatedAt | UpdatedAt | timestamptz | NOT NULL (defaults to UtcNow if null) |
| FacilityID | FacilityID | integer | NOT NULL (defaults to 0 if null) |

**Note:** PostgreSQL table uses PascalCase column names with double quotes

**Code Location:** `PostgresRepository.cs:748-846`

---

## 9. JOB REQUEST Sync (PostgreSQL → SQL Server)

**Source:** `BadgeRequest` (PostgreSQL)  
**Target:** `gk.JobRequest` (SQL Server)

| PostgreSQL Field | SQL Server Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| RequestID | *(not mapped)* | bigint | Portal ID (stored in internal_request_id) |
| facilityID | FacilityID | bigint | Required (throws if null) |
| WorkDepartment | WorkDepartmentID | bigint | Defaults to 1 if null |
| companyID | CompanyID | bigint | Required (throws if null) |
| *(not in source)* | AccessTypeID | bigint | Defaults to 1 |
| ISNetStatus | IsNetStatusID | bigint | Defaults to 1 if null |
| submitted_by_user_id → email lookup | SubmittedByUserID | bigint | Looked up via SiteUser.Email |
| *(not in source)* | Status | varchar | Set to "Pending" |
| JobStart | RequestedStartDate | datetime | DateOnly converted to DateTime |
| JobEnd | RequestedEndDate | datetime | DateOnly converted to DateTime |
| JobDescription | Notes | varchar/text | |
| *(auto)* | JobRequestID | bigint | Auto-generated (returned) |
| *(mapped back)* | internal_request_id | bigint | Set after insert (SQL Server ID) |

**Special Processing:**
- `submitted_by_user_id` (UUID) → Lookup `portal_user.email` → Lookup `gk.SiteUser.SiteUserID` by email
- Date conversion: PostgreSQL `date` → SQL Server `datetime` (DateOnly → DateTime)
- After insert, `internal_request_id` is set back to PostgreSQL `BadgeRequest.internal_request_id`

**Code Location:** 
- Query: `PostgresRepository.cs:607-681`
- Insert: `SqlServerRepository.cs:138-237`
- Mark Imported: `PostgresRepository.cs:706-732`

---

## 10. JOB REQUEST CONTRACTOR Sync (PostgreSQL → SQL Server)

**Source:** `BadgeRequest_Contractor` (PostgreSQL)  
**Target:** `gk.JobRequestContractor` (SQL Server)

| PostgreSQL Field | SQL Server Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| id | *(not mapped)* | bigint | Portal contractor line ID |
| RequestID | *(not mapped)* | bigint | Links to BadgeRequest |
| ContractorID | ContractorID | bigint | Required (throws if null) |
| *(from parent)* | ContractorStartDate | datetime | From parent BadgeRequest.JobStart |
| *(from parent)* | ContractorEndDate | datetime | From parent BadgeRequest.JobEnd |
| *(from parent)* | Notes | varchar/text | From parent BadgeRequest.JobDescription |
| JobRequestID | JobRequestID | bigint | From parent insert (SQL Server JobRequestID) |
| *(auto)* | JobRequestContractorID | bigint | Auto-generated (returned) |

**Special Processing:**
- Dates come from parent `BadgeRequest` (JobStart, JobEnd)
- Dates are passed via `lineWithDates` object in sync code

**Code Location:** 
- Query: `PostgresRepository.cs:683-692`
- Insert: `SqlServerRepository.cs:239-259`
- Date assignment: `SyncService.cs:473-475`

---

## 11. JOB REQUEST CONTRACTOR GATE Sync (PostgreSQL → SQL Server)

**Source:** `BadgeRequest_Contractor.GateID` (PostgreSQL)  
**Target:** `gk.JobRequestContractorGate` (SQL Server)

| PostgreSQL Field | SQL Server Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| GateID (from BadgeRequest_Contractor) | GateID | bigint | Required (throws if null) |
| id (contractor line id) | *(not mapped)* | bigint | Used to query gates |
| JobRequestContractorID | JobRequestContractorID | bigint | From parent insert |
| *(auto)* | JobRequestContractorGateID | bigint | Auto-generated |

**Special Processing:**
- Query returns `GateID as gate_id` and `id as portal_job_request_contractor_id`
- Can use either `gate_id` or `GateID` field from result

**Code Location:** 
- Query: `PostgresRepository.cs:694-704`
- Insert: `SqlServerRepository.cs:261-277`

---

## 12. JOB REQUEST REVERSE Sync (SQL Server → PostgreSQL) - BIDIRECTIONAL

**Source:** `gk.JobRequest` (SQL Server)  
**Target:** `BadgeRequest` (PostgreSQL)

**Direction:** SQL Server → PostgreSQL (reverse sync)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| JobRequestID | *(not mapped)* | bigint | Used in WHERE clause (via internal_request_id) |
| FacilityID | facilityID | bigint | |
| WorkDepartmentID | WorkDepartment | bigint | |
| CompanyID | companyID | bigint | |
| IsNetStatusID | ISNetStatus | bigint | |
| RequestedStartDate | JobStart | date | DateTime → DateOnly conversion |
| RequestedEndDate | JobEnd | date | DateTime → DateOnly conversion |
| Notes | JobDescription | text | |
| Status | requestStatus | varchar/text | |
| UpdatedDate/CreatedDate | *(compared)* | datetime | Used for timestamp-based conflict resolution |
| *(auto)* | updated_at | timestamptz | Auto-set on update |

**Matching:** Uses `internal_request_id = JobRequestID` to match records

**Conflict Resolution:** Timestamp-based - if SQL Server `UpdatedDate` > PostgreSQL `updated_at`, sync SQL → PostgreSQL

**Code Location:** 
- Query: `SqlServerRepository.cs:287-304`
- Update: `PostgresRepository.cs:748-810`
- Orchestration: `SyncService.cs:525-600`

---

## 13. JOB REQUEST CONTRACTOR REVERSE Sync (SQL Server → PostgreSQL) - BIDIRECTIONAL

**Source:** `gk.JobRequestContractor` (SQL Server)  
**Target:** `BadgeRequest_Contractor` (PostgreSQL) and parent `BadgeRequest` (PostgreSQL)

**Direction:** SQL Server → PostgreSQL (reverse sync)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| JobRequestContractorID | *(not mapped)* | bigint | Used for matching |
| JobRequestID | *(not mapped)* | bigint | Used to find parent BadgeRequest |
| ContractorID | ContractorID | bigint | Updates BadgeRequest_Contractor.ContractorID |
| ContractorStartDate | JobStart (parent) | date | Updates parent BadgeRequest.JobStart |
| ContractorEndDate | JobEnd (parent) | date | Updates parent BadgeRequest.JobEnd |
| Notes | JobDescription (parent) | text | Updates parent BadgeRequest.JobDescription |
| UpdatedDate/CreatedDate | *(compared)* | datetime | Used for timestamp-based conflict resolution |

**Special Processing:**
- Contractor dates/notes update the parent `BadgeRequest`, not `BadgeRequest_Contractor` directly (per CSV mapping)
- ContractorID updates `BadgeRequest_Contractor.ContractorID` if changed

**Matching:** Uses `JobRequestID` → find `BadgeRequest` by `internal_request_id` → find `BadgeRequest_Contractor` by `RequestID` and `ContractorID`

**Conflict Resolution:** Timestamp-based - compares SQL Server `UpdatedDate` with parent `BadgeRequest.updated_at`

**Code Location:** 
- Query: `SqlServerRepository.cs:306-320`
- Update: `PostgresRepository.cs:812-880`
- Orchestration: `SyncService.cs:602-700`

---

## 14. JOB REQUEST CONTRACTOR GATE REVERSE Sync (SQL Server → PostgreSQL) - BIDIRECTIONAL

**Source:** `gk.JobRequestContractorGate` (SQL Server)  
**Target:** `BadgeRequest_Contractor.GateID` (PostgreSQL)

**Direction:** SQL Server → PostgreSQL (reverse sync)

| SQL Server Field | PostgreSQL Field | Data Type | Notes |
|-----------------|------------------|-----------|-------|
| JobRequestContractorGateID | *(not mapped)* | bigint | Used for matching |
| JobRequestContractorID | *(not mapped)* | bigint | Used to find BadgeRequest_Contractor |
| GateID | GateID | bigint | Updates BadgeRequest_Contractor.GateID |

**Matching:** Uses `JobRequestContractorID` → find `JobRequestContractor` → find `BadgeRequest` → find `BadgeRequest_Contractor` by `RequestID` and `ContractorID`

**Code Location:** 
- Query: `SqlServerRepository.cs:322-336`
- Update: `PostgresRepository.cs:882-895`
- Orchestration: `SyncService.cs:602-700` (integrated into contractor sync)

---

## Summary of Sync Operations

### SQL Server → PostgreSQL (Lookup Tables)
1. ✅ Contractors
2. ✅ Companies  
3. ✅ AccessTypes
4. ✅ Gates
5. ✅ Facilities
6. ✅ WorkDepartments
7. ✅ IsNetStatuses
8. ✅ Approvers

### PostgreSQL → SQL Server (Job Requests) - Forward Sync
1. ✅ BadgeRequest → JobRequest
2. ✅ BadgeRequest_Contractor → JobRequestContractor
3. ✅ BadgeRequest_Contractor.GateID → JobRequestContractorGate

### SQL Server → PostgreSQL (Job Requests) - Reverse Sync (Bidirectional)
1. ✅ JobRequest → BadgeRequest (all fields, timestamp-based conflict resolution)
2. ✅ JobRequestContractor → BadgeRequest_Contractor (dates/notes update parent BadgeRequest)
3. ✅ JobRequestContractorGate → BadgeRequest_Contractor.GateID

---

## Common Issues & Field Name Mismatches

### Case Sensitivity
- **PostgreSQL:** Uses mixed case for `BadgeRequest`, `BadgeRequest_Contractor`, `Approver` tables (PascalCase)
- **SQL Server:** Uses PascalCase for all tables
- **PostgreSQL:** Uses lowercase for lookup tables (`contractor`, `company`, etc.)

### Field Name Differences
- `companyID` (PostgreSQL BadgeRequest) vs `CompanyID` (SQL Server)
- `facilityID` (PostgreSQL BadgeRequest) vs `FacilityID` (SQL Server)
- `WorkDepartment` (PostgreSQL BadgeRequest) vs `WorkDepartmentID` (SQL Server)
- `ISNetStatus` (PostgreSQL BadgeRequest) vs `IsNetStatusID` (SQL Server)
- `requestStatus` (PostgreSQL BadgeRequest) vs `Status` (SQL Server)

### Data Type Conversions
- PostgreSQL `date` → SQL Server `datetime` (DateOnly → DateTime)
- PostgreSQL `UUID` (portal_user_id) → SQL Server `bigint` (via email lookup)

### Missing Fields / Defaults
- `AccessTypeID` defaults to 1 in SQL Server (not in PostgreSQL BadgeRequest)
- `Status` defaults to "Pending" in SQL Server
- `WorkDepartmentID` defaults to 1 if null
- `IsNetStatusID` defaults to 1 if null

---

## Sync Cycle Order

The sync service executes in the following order:

1. **Sync lookup tables** (SQL Server → PostgreSQL)
2. **Sync approvers** (SQL Server → PostgreSQL)
3. **Sync job requests forward** (PostgreSQL → SQL Server)
4. **Sync job request contractors forward** (PostgreSQL → SQL Server)
5. **Sync job request gates forward** (PostgreSQL → SQL Server)
6. **Sync job requests reverse** (SQL Server → PostgreSQL) - Includes all fields, not just status
7. **Sync job request contractors reverse** (SQL Server → PostgreSQL)

## Conflict Resolution

**Timestamp-Based Change Detection:**
- Compares `UpdatedDate`/`CreatedDate` from SQL Server with `updated_at` from PostgreSQL
- If SQL Server timestamp > PostgreSQL timestamp: Sync SQL → PostgreSQL
- If PostgreSQL timestamp > SQL Server timestamp: Skip (will sync forward in next cycle)
- Most recent update wins

## Edit Instructions

To correct field mappings, edit the following files:

1. **Lookup Table Mappings:** `PostgresRepository.cs` (lines 335-554)
2. **Approver Mapping:** `PostgresRepository.cs` (lines 748-846)
3. **Job Request Query (Forward):** `PostgresRepository.cs` (lines 607-681)
4. **Job Request Insert (Forward):** `SqlServerRepository.cs` (lines 138-237)
5. **Contractor Line Insert (Forward):** `SqlServerRepository.cs` (lines 239-259)
6. **Gate Insert (Forward):** `SqlServerRepository.cs` (lines 261-277)
7. **Job Request Reverse Sync Queries:** `SqlServerRepository.cs` (lines 287-336)
8. **Job Request Reverse Sync Updates:** `PostgresRepository.cs` (lines 748-895)
9. **Reverse Sync Orchestration:** `SyncService.cs` (lines 525-700)
10. **Sync Cycle:** `SyncService.cs` (lines 186-217)

