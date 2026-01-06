// src/index.ts
import 'dotenv/config';
import { acquireSyncLock, releaseSyncLock } from './locks/syncLock';
import { validatePgSchema } from './sync/validatePgSchema';
import { runSync } from './sync/syncEngine';

const SYNC_INTERVAL_MS = parseInt(process.env.SYNC_INTERVAL_MS ?? '600000', 10);
const RUN_ONCE = process.argv.includes('--once');

let syncInterval: NodeJS.Timeout | null = null;
let isShuttingDown = false;

async function runSyncWithLock(): Promise<void> {
  const startTime = new Date();
  console.log(`[${startTime.toISOString()}] Sync started`);
  
  const lockAcquired = await acquireSyncLock();
  
  if (!lockAcquired) {
    console.log(`[${new Date().toISOString()}] Another sync is already running. Skipping.`);
    return;
  }
  
  try {
    const metrics = await runSync();
    
    const endTime = new Date();
    const duration = (endTime.getTime() - startTime.getTime()) / 1000;
    console.log(`[${endTime.toISOString()}] Sync completed successfully (duration: ${duration.toFixed(2)}s)`);
    
    // Log summary metrics
    const totalFetchedSql = metrics.reduce((sum, m) => sum + m.fetchedSql, 0);
    const totalFetchedPg = metrics.reduce((sum, m) => sum + m.fetchedPg, 0);
    const totalUpsertedPg = metrics.reduce((sum, m) => sum + m.upsertedPg, 0);
    const totalUpsertedSql = metrics.reduce((sum, m) => sum + m.upsertedSql, 0);
    console.log(
      `[${endTime.toISOString()}] Summary: ` +
      `fetched SQL=${totalFetchedSql}, fetched PG=${totalFetchedPg}, ` +
      `upserted PG=${totalUpsertedPg}, upserted SQL=${totalUpsertedSql}`
    );
  } catch (error: any) {
    const errorTime = new Date();
    console.error(`[${errorTime.toISOString()}] Sync error:`, error?.message || error);
    console.error(error);
    throw error;
  } finally {
    await releaseSyncLock();
  }
}

async function shutdown(): Promise<void> {
  if (isShuttingDown) {
    return;
  }
  isShuttingDown = true;
  
  console.log(`[${new Date().toISOString()}] Shutting down...`);
  
  if (syncInterval) {
    clearInterval(syncInterval);
    syncInterval = null;
  }
  
  await releaseSyncLock();
  
  console.log(`[${new Date().toISOString()}] Shutdown complete`);
  process.exit(0);
}

process.on('SIGINT', async () => {
  console.log(`[${new Date().toISOString()}] Received SIGINT`);
  await shutdown();
});

process.on('SIGTERM', async () => {
  console.log(`[${new Date().toISOString()}] Received SIGTERM`);
  await shutdown();
});

async function startup(): Promise<void> {
  try {
    // Validate Postgres schema before starting
    console.log(`[${new Date().toISOString()}] Validating Postgres schema...`);
    await validatePgSchema();
    
    if (RUN_ONCE) {
      // Run sync once and exit
      console.log(`[${new Date().toISOString()}] Running one-time sync...`);
      await runSyncWithLock();
      console.log(`[${new Date().toISOString()}] One-time sync completed. Exiting.`);
      process.exit(0);
    } else {
      // Run initial sync
      await runSyncWithLock();
      
      // Start interval for periodic syncs
      syncInterval = setInterval(() => {
        if (!isShuttingDown) {
          runSyncWithLock().catch((error) => {
            console.error(`[${new Date().toISOString()}] Fatal error in scheduled sync:`, error);
          });
        }
      }, SYNC_INTERVAL_MS);
      
      console.log(`[${new Date().toISOString()}] GateKeeper Agent started (sync interval: ${SYNC_INTERVAL_MS / 1000}s)`);
    }
  } catch (error: any) {
    console.error(`[${new Date().toISOString()}] Fatal error on startup:`, error?.message || error);
    console.error(error);
    process.exit(1);
  }
}

process.stdin.resume();
startup();

