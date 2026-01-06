// src/pg.ts
import 'dotenv/config';
import { Client, Pool, ClientConfig, PoolConfig } from 'pg';

export interface PgConfig {
  host: string;
  port: number;
  database: string;
  user: string;
  password: string;
}

/**
 * Builds Postgres configuration from environment variables.
 * Parses PG_CONNECTION_STRING as a URL and extracts connection parameters.
 */
export function buildPgConfigFromEnv(): PgConfig {
  const connectionString = process.env.PG_CONNECTION_STRING;
  
  if (!connectionString) {
    throw new Error('PG_CONNECTION_STRING environment variable is required');
  }

  try {
    const url = new URL(connectionString);
    
    // Extract database from pathname (remove leading slash)
    const database = url.pathname.slice(1) || 'postgres';
    
    // Decode username and password (they may be URL-encoded)
    const user = url.username ? decodeURIComponent(url.username) : '';
    const password = url.password ? decodeURIComponent(url.password) : '';
    
    // Extract host and port
    const host = url.hostname || 'localhost';
    const port = url.port ? parseInt(url.port, 10) : 5432;

    if (!user) {
      throw new Error('PG_CONNECTION_STRING must include a username');
    }

    return {
      host,
      port,
      database,
      user,
      password,
    };
  } catch (error: any) {
    if (error instanceof TypeError && error.message.includes('Invalid URL')) {
      throw new Error(`Invalid PG_CONNECTION_STRING format: ${error.message}`);
    }
    throw error;
  }
}

/**
 * Gets SSL configuration based on PG_SSL_STRICT environment variable.
 */
export function getPgSslConfig(): { rejectUnauthorized: boolean } {
  const strict = process.env.PG_SSL_STRICT === 'true';
  return { rejectUnauthorized: strict };
}

let pgClient: Client | null = null;
let pgPool: Pool | null = null;

/**
 * Gets or creates a Postgres Client instance.
 * Uses explicit connection fields instead of connectionString.
 */
export function getPgClient(): Client {
  if (pgClient) {
    return pgClient;
  }

  const config = buildPgConfigFromEnv();
  const ssl = getPgSslConfig();

  pgClient = new Client({
    ...config,
    ssl,
  });

  return pgClient;
}

/**
 * Gets or creates a Postgres Pool instance.
 * Uses explicit connection fields instead of connectionString.
 */
export function getPgPool(): Pool {
  if (pgPool) {
    return pgPool;
  }

  const config = buildPgConfigFromEnv();
  const ssl = getPgSslConfig();

  pgPool = new Pool({
    ...config,
    ssl,
    // Critical: Increased pool size for FK validation + upsert + retries
    max: 5,
    connectionTimeoutMillis: 30000,
    // Good hygiene
    idleTimeoutMillis: 30000,
    keepAlive: true,
  });

  pgPool.on('error', (err: Error) => {
    console.error('❌ PG Pool error:', err);
    pgPool = null;
  });

  return pgPool;
}

/**
 * Closes the Postgres client connection.
 */
export async function closePgClient(): Promise<void> {
  if (pgClient) {
    await pgClient.end();
    pgClient = null;
  }
}

/**
 * Closes the Postgres pool connection.
 */
export async function closePgPool(): Promise<void> {
  if (pgPool) {
    await pgPool.end();
    pgPool = null;
  }
}

export { Client, Pool };

