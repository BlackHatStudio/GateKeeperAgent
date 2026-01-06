"use strict";
Object.defineProperty(exports, "__esModule", { value: true });
exports.validatePgSchema = validatePgSchema;
// src/sync/validatePgSchema.ts
const pg_1 = require("../pg");
const syncPlan_1 = require("./syncPlan");
/**
 * Validates that all required Postgres tables exist and are accessible.
 * Called at startup to fail fast if schema is incomplete.
 * Uses proper quoted identifiers for mixed-case table names.
 */
async function validatePgSchema() {
    const pool = (0, pg_1.getPgPool)();
    // NOTE: Do NOT call pool.connect() - pool.query() handles connections internally
    const allTables = [
        ...syncPlan_1.SYNC_PLAN.bidirectional,
        ...syncPlan_1.SYNC_PLAN.sqlToPgOnly,
    ];
    const missingTables = [];
    for (const mapping of allTables) {
        try {
            // Use quoted identifiers for table name (handles mixed-case)
            const result = await pool.query(`
        SELECT table_schema, table_name
        FROM information_schema.tables
        WHERE table_schema = $1
          AND table_name = $2
      `, [mapping.pgSchema, mapping.pgTable]);
            if (result.rows.length === 0) {
                // Show the properly quoted identifier in error message
                const quotedTable = mapping.pgTable.includes('_') || mapping.pgTable[0] === mapping.pgTable[0].toUpperCase()
                    ? `"${mapping.pgTable}"`
                    : mapping.pgTable;
                missingTables.push(`${mapping.pgSchema}.${quotedTable}`);
            }
        }
        catch (error) {
            throw new Error(`Failed to check table ${mapping.pgSchema}.${mapping.pgTable}: ${error.message}`);
        }
    }
    if (missingTables.length > 0) {
        throw new Error(`❌ FATAL: Missing required Postgres tables:\n  ${missingTables.join('\n  ')}\n` +
            `Agent cannot proceed. Please create these tables before running the sync agent.`);
    }
    console.log(`✅ Postgres schema validation passed: all ${allTables.length} required tables exist`);
}
