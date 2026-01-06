"use strict";
var __importDefault = (this && this.__importDefault) || function (mod) {
    return (mod && mod.__esModule) ? mod : { "default": mod };
};
Object.defineProperty(exports, "__esModule", { value: true });
exports.sql = void 0;
exports.getPool = getPool;
// src/db.ts
require("dotenv/config");
const mssql_1 = __importDefault(require("mssql"));
exports.sql = mssql_1.default;
let poolPromise = null;
async function getPool() {
    if (poolPromise && poolPromise.connected) {
        return poolPromise;
    }
    if (!poolPromise) {
        const { DB_SERVER, DB_PORT, DB_INSTANCE, DB_NAME, DB_USER, DB_PASSWORD, DB_ENCRYPT, DB_TRUST_SERVER_CERT, DB_AUTH, } = process.env;
        if (!DB_SERVER || !DB_NAME || !DB_USER || !DB_PASSWORD) {
            console.error('❌ Missing DB env vars', {
                DB_SERVER,
                DB_NAME,
                DB_USER,
                DB_PASSWORD: DB_PASSWORD ? '***' : undefined,
            });
            throw new Error('Database configuration incomplete');
        }
        const config = {
            server: DB_INSTANCE && DB_INSTANCE.trim().length > 0
                ? `${DB_SERVER}\\${DB_INSTANCE}`
                : DB_SERVER,
            database: DB_NAME,
            options: {
                encrypt: String(DB_ENCRYPT || '').toLowerCase() === 'true',
                trustServerCertificate: String(DB_TRUST_SERVER_CERT || '').toLowerCase() === 'true',
                port: DB_PORT ? Number(DB_PORT) : undefined,
            },
        };
        if (String(DB_AUTH || 'sql').toLowerCase() === 'windows') {
            config.authentication = {
                type: 'ntlm',
                options: {},
            };
        }
        else {
            config.user = DB_USER;
            config.password = DB_PASSWORD;
        }
        poolPromise = new mssql_1.default.ConnectionPool(config);
        poolPromise.on('error', (err) => {
            console.error('❌ SQL Pool error:', err);
            poolPromise = null;
        });
        try {
            await poolPromise.connect();
            console.log('✅ SQL connected');
        }
        catch (err) {
            console.error('❌ Failed to connect to SQL:', err?.message || err);
            poolPromise = null;
            throw err;
        }
    }
    return poolPromise;
}
