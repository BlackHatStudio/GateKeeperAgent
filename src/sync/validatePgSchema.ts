// src/sync/validatePgSchema.ts
import { getPgPool } from '../pg';
import { SYNC_PLAN } from './syncPlan';

/**
 * Validates that all required Postgres tables exist and are accessible.
 * Called at startup to fail fast if schema is incomplete.
 * Uses proper quoted identifiers for mixed-case table names.
 */
export async function validatePgSchema(): Promise<void> {
  const pool = getPgPool();
  // NOTE: Do NOT call pool.connect() - pool.query() handles connections internally

  const allTables = [
    ...SYNC_PLAN.bidirectional,
    ...SYNC_PLAN.sqlToPgOnly,
  ];

  const missingTables: string[] = [];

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
    } catch (error: any) {
      throw new Error(
        `Failed to check table ${mapping.pgSchema}.${mapping.pgTable}: ${error.message}`
      );
    }
  }

  if (missingTables.length > 0) {
    throw new Error(
      `❌ FATAL: Missing required Postgres tables:\n  ${missingTables.join('\n  ')}\n` +
      `Agent cannot proceed. Please create these tables before running the sync agent.`
    );
  }

  console.log(`✅ Postgres schema validation passed: all ${allTables.length} required tables exist`);
}

