require('dotenv').config();
const dns = require('dns');
dns.setServers(['8.8.8.8', '1.1.1.1']);

const { Client } = require('pg');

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
  } catch (error) {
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

(async () => {
  try {
    const config = buildPgConfigFromEnv();
    const ssl = getPgSslConfig();
    
    const client = new Client({
      ...config,
      ssl,
    });

    await client.connect();
    const result = await client.query('SELECT now() as now, current_user as user');
    console.log('PG OK:', result.rows[0]);
    await client.end();
    process.exit(0);
  } catch (error) {
    console.error('PG FAIL:', error.code || error.message);
    process.exit(1);
  }
})();
