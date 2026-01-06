"use strict";
Object.defineProperty(exports, "__esModule", { value: true });
exports.Pool = exports.Client = void 0;
exports.buildPgConfigFromEnv = buildPgConfigFromEnv;
exports.getPgSslConfig = getPgSslConfig;
exports.getPgClient = getPgClient;
exports.getPgPool = getPgPool;
exports.closePgClient = closePgClient;
exports.closePgPool = closePgPool;
// src/pg.ts
require("dotenv/config");
const pg_1 = require("pg");
Object.defineProperty(exports, "Client", { enumerable: true, get: function () { return pg_1.Client; } });
Object.defineProperty(exports, "Pool", { enumerable: true, get: function () { return pg_1.Pool; } });
/**
 * Builds Postgres configuration from environment variables.
 * Parses PG_CONNECTION_STRING as a URL and extracts connection parameters.
 */
function buildPgConfigFromEnv() {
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
    }
    catch (error) {
        if (error instanceof TypeError && error.message.includes('Invalid URL')) {
            throw new Error(`Invalid PG_CONNECTION_STRING format: ${error.message}`);
        }
        throw error;
    }
}
/**
 * Gets SSL configuration based on PG_SSL_STRICT environment variable.
 */
function getPgSslConfig() {
    const strict = process.env.PG_SSL_STRICT === 'true';
    return { rejectUnauthorized: strict };
}
let pgClient = null;
let pgPool = null;
/**
 * Gets or creates a Postgres Client instance.
 * Uses explicit connection fields instead of connectionString.
 */
function getPgClient() {
    if (pgClient) {
        return pgClient;
    }
    const config = buildPgConfigFromEnv();
    const ssl = getPgSslConfig();
    pgClient = new pg_1.Client({
        ...config,
        ssl,
    });
    return pgClient;
}
/**
 * Gets or creates a Postgres Pool instance.
 * Uses explicit connection fields instead of connectionString.
 */
function getPgPool() {
    if (pgPool) {
        return pgPool;
    }
    const config = buildPgConfigFromEnv();
    const ssl = getPgSslConfig();
    pgPool = new pg_1.Pool({
        ...config,
        ssl,
        // Critical: Increased pool size for FK validation + upsert + retries
        max: 5,
        connectionTimeoutMillis: 30000,
        // Good hygiene
        idleTimeoutMillis: 30000,
        keepAlive: true,
    });
    pgPool.on('error', (err) => {
        console.error('❌ PG Pool error:', err);
        pgPool = null;
    });
    return pgPool;
}
/**
 * Closes the Postgres client connection.
 */
async function closePgClient() {
    if (pgClient) {
        await pgClient.end();
        pgClient = null;
    }
}
/**
 * Closes the Postgres pool connection.
 */
async function closePgPool() {
    if (pgPool) {
        await pgPool.end();
        pgPool = null;
    }
}
