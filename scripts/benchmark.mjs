import { spawn } from 'node:child_process'
import { randomUUID } from 'node:crypto'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { performance } from 'node:perf_hooks'

const scriptDirectory = path.dirname(fileURLToPath(import.meta.url))
const rowCount = readIntegerArgument('--rows', 100_000)
const concurrency = readIntegerArgument('--concurrency', 8)
const keepData = process.argv.includes('--keep-data')
const twoTenantImport = process.argv.includes('--two-tenant-import')
const apiBaseUrl = (process.env.CANDIDATE_API_URL || 'http://localhost:5275').replace(/\/$/, '')
const token = process.env.CANDIDATE_JWT

if (rowCount < 1 || rowCount > 10_000_000) {
  throw new Error('--rows must be between 1 and 10000000.')
}
if (concurrency < 1 || concurrency > 100) {
  throw new Error('--concurrency must be between 1 and 100.')
}
if (!token) {
  throw new Error('Set CANDIDATE_JWT to a valid login token before running the benchmark.')
}

const primaryTenantId = readTenantId(token, 'CANDIDATE_JWT')
const batches = [createBatch(token, primaryTenantId)]

if (twoTenantImport) {
  const secondToken = process.env.CANDIDATE_JWT_SECOND
  if (!secondToken) {
    throw new Error('--two-tenant-import requires CANDIDATE_JWT_SECOND for a second tenant.')
  }
  const secondTenantId = readTenantId(secondToken, 'CANDIDATE_JWT_SECOND')
  if (secondTenantId === primaryTenantId) {
    throw new Error('The two JWTs must belong to different tenants.')
  }
  batches.push(createBatch(secondToken, secondTenantId))
}

const queryScenarios = [
  (location) => `page=1&pageSize=20&sortBy=createdAt&sortOrder=desc${location}`,
  (location) => `page=1&pageSize=20&sortBy=age&sortOrder=asc&education=B.Tech%2CM.Tech%2CMBA${location}`,
  (location) => `page=2&pageSize=20&sortBy=lastLoginAt&sortOrder=desc&gender=Female${location}`,
]
const latenciesMs = []
let requestErrors = 0
const httpStatusErrorCounts = {}
const requestErrorTypeCounts = {}
const startedAt = performance.now()

function readIntegerArgument(name, fallback) {
  const index = process.argv.indexOf(name)
  if (index === -1) return fallback
  const value = Number(process.argv[index + 1])
  if (!Number.isSafeInteger(value)) throw new Error(`${name} requires an integer value.`)
  return value
}

function decodeJwtPayload(jwt) {
  const payload = jwt.split('.')[1]
  if (!payload) throw new Error('The provided token is not a valid JWT.')
  return JSON.parse(Buffer.from(payload, 'base64url').toString('utf8'))
}

function readTenantId(jwt, variableName) {
  const tenantId = Number(decodeJwtPayload(jwt).tenant_id)
  if (!Number.isInteger(tenantId) || tenantId < 1) {
    throw new Error(`${variableName} does not contain a valid tenant_id claim.`)
  }
  return tenantId
}

function createBatch(batchToken, tenantId) {
  const batchId = randomUUID().replaceAll('-', '')
  return {
    token: batchToken,
    tenantId,
    batchId,
    location: twoTenantImport ? `load-${batchId}` : null,
    finished: false,
  }
}

function sqlLiteral(value) {
  return `'${String(value).replaceAll("'", "''")}'`
}

function batchSettingsSql(batch) {
  return [
    ['benchmark.row_count', rowCount],
    ['benchmark.tenant_id', batch.tenantId],
    ['benchmark.batch_id', batch.batchId],
    ['benchmark.location_mode', batch.location ? 'fixed' : 'varied'],
    ['benchmark.location_value', batch.location || 'Kochi'],
  ].map(([name, value]) =>
    `SELECT set_config('${name}', ${sqlLiteral(value)}, false);`,
  ).join('\n')
}

function incrementCount(counts, key) {
  counts[key] = (counts[key] || 0) + 1
}

function runPsql(args, input = '') {
  return new Promise((resolve, reject) => {
    const child = spawn('psql', [
      '-X',
      '-v',
      'ON_ERROR_STOP=1',
      '-h',
      process.env.PGHOST || 'localhost',
      '-p',
      process.env.PGPORT || '5432',
      '-U',
      process.env.PGUSER || 'postgres',
      '-d',
      process.env.PGDATABASE || 'candidate_search_db',
      ...args,
    ], { env: process.env, stdio: ['pipe', 'pipe', 'pipe'] })

    let stdout = ''
    let stderr = ''
    child.stdout.setEncoding('utf8').on('data', (chunk) => { stdout += chunk })
    child.stderr.setEncoding('utf8').on('data', (chunk) => { stderr += chunk })
    child.on('error', reject)
    child.on('close', (code) => {
      if (code === 0) resolve(stdout.trim())
      else reject(new Error(`psql exited with code ${code}: ${stderr.trim()}`))
    })
    child.stdin.end(input)
  })
}

async function searchWorker(batch) {
  let scenarioIndex = 0
  const locationQuery = batch.location
    ? `&location=${encodeURIComponent(batch.location)}`
    : '&location=Kochi'
  while (!batch.finished) {
    const requestStartedAt = performance.now()
    try {
      const response = await fetch(
        `${apiBaseUrl}/api/candidates/search?${queryScenarios[scenarioIndex](locationQuery)}`,
        {
          headers: { Authorization: `Bearer ${batch.token}` },
          signal: AbortSignal.timeout(30_000),
        },
      )
      if (!response.ok) {
        requestErrors++
        incrementCount(httpStatusErrorCounts, response.status)
        await response.arrayBuffer()
      } else {
        await response.json()
        latenciesMs.push(performance.now() - requestStartedAt)
      }
    } catch (error) {
      requestErrors++
      const errorType = error instanceof Error ? error.name : typeof error
      incrementCount(requestErrorTypeCounts, errorType)
    }
    scenarioIndex = (scenarioIndex + 1) % queryScenarios.length
  }
}

async function verifyTenantBatchCounts() {
  if (!twoTenantImport) return

  for (const batch of batches) {
    const ownCount = await getCount(batch, batch.location)
    if (ownCount !== rowCount) {
      throw new Error(`Tenant ${batch.tenantId} expected ${rowCount} imported rows; API returned ${ownCount}.`)
    }

    const otherBatch = batches.find((candidate) => candidate !== batch)
    const crossTenantCount = await getCount(batch, otherBatch.location)
    if (crossTenantCount !== 0) {
      throw new Error(`Tenant ${batch.tenantId} could see ${crossTenantCount} rows from another tenant.`)
    }
  }
}

async function getCount(batch, location) {
  const query = new URLSearchParams({ page: '1', pageSize: '1', location })
  const response = await fetch(`${apiBaseUrl}/api/candidates/search?${query}`, {
    headers: { Authorization: `Bearer ${batch.token}` },
    signal: AbortSignal.timeout(30_000),
  })
  if (!response.ok) throw new Error(`Isolation check failed with HTTP ${response.status}.`)
  const result = await response.json()
  return result.totalCount
}

async function main() {
  const postgresVersion = await runPsql(['-At', '-c', 'SHOW server_version;'])
  const insertStartedAt = performance.now()
  const insertPromises = batches.map(async (batch) => {
    const batchStartedAt = performance.now()
    try {
      const output = await runPsql([
        '-c', batchSettingsSql(batch),
        '-f', path.join(scriptDirectory, 'seed-benchmark-candidates.sql'),
      ])
      return {
        batchId: batch.batchId,
        tenantId: batch.tenantId,
        rowsRequested: rowCount,
        insertOutput: output,
        insertDurationSeconds: round((performance.now() - batchStartedAt) / 1000),
        insertRowsPerSecond: Math.round(rowCount / ((performance.now() - batchStartedAt) / 1000)),
      }
    } finally {
      batch.finished = true
    }
  })

  try {
    const workerPromises = batches.flatMap((batch) =>
      Array.from({ length: concurrency }, () => searchWorker(batch)))
    const settled = await Promise.allSettled([...insertPromises, ...workerPromises])
    const failed = settled.find((result) => result.status === 'rejected')
    if (failed?.status === 'rejected') throw failed.reason

    const insertResults = settled
      .slice(0, insertPromises.length)
      .map((result) => result.status === 'fulfilled' ? result.value : null)
    const benchmarkSeconds = (performance.now() - insertStartedAt) / 1000
    await verifyTenantBatchCounts()

    const sortedLatencies = [...latenciesMs].sort((a, b) => a - b)
    const averageMs = latenciesMs.length
      ? latenciesMs.reduce((sum, latency) => sum + latency, 0) / latenciesMs.length
      : null
    const p95Ms = sortedLatencies.length
      ? sortedLatencies[Math.ceil(sortedLatencies.length * 0.95) - 1]
      : null

    console.log(JSON.stringify({
      batchIds: batches.map(({ batchId, tenantId }) => ({ batchId, tenantId })),
      rowsPerTenant: rowCount,
      tenantImports: insertResults,
      searchConcurrencyPerTenant: concurrency,
      totalSearchConcurrency: concurrency * batches.length,
      successfulSearchRequests: latenciesMs.length,
      searchRequestsPerSecond: round(latenciesMs.length / benchmarkSeconds),
      searchAverageLatencyMs: averageMs === null ? null : round(averageMs),
      searchP95LatencyMs: p95Ms === null ? null : round(p95Ms),
      searchErrors: requestErrors,
      searchErrorDetails: {
        httpStatusCounts: httpStatusErrorCounts,
        requestErrorTypeCounts,
      },
      benchmarkDurationSeconds: round(benchmarkSeconds),
      environment: {
        os: `${os.type()} ${os.release()} ${os.arch()}`,
        cpu: os.cpus()[0]?.model || 'unknown',
        logicalCpuCount: os.cpus().length,
        memoryGiB: round(os.totalmem() / (1024 ** 3)),
        node: process.version,
        postgresql: postgresVersion,
      },
      benchmarkData: keepData ? 'retained' : 'removed-after-test',
      tenantIsolation: twoTenantImport ? 'verified by API result counts' : 'not tested in this run',
    }, null, 2))
  } finally {
    for (const batch of batches) batch.finished = true
    if (!keepData) {
      await Promise.all(batches.map((batch) =>
        runPsql([
          '-c',
          `SELECT set_config('benchmark.batch_id', ${sqlLiteral(batch.batchId)}, false);`,
          '-f',
          path.join(scriptDirectory, 'remove-benchmark-batch.sql'),
        ])))
    }
  }
}

function round(value) {
  return Math.round(value * 100) / 100
}

main().catch((error) => {
  console.error(error.message)
  process.exitCode = 1
})
