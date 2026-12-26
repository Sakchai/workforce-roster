import fs from 'node:fs';
import path from 'node:path';

const lockfilePath = path.resolve(process.cwd(), 'package-lock.json');
const pkgPath = path.resolve(process.cwd(), 'package.json');

function extractPackages() {
  const packagesMap = new Map();

  if (fs.existsSync(lockfilePath)) {
    const lockData = JSON.parse(fs.readFileSync(lockfilePath, 'utf8'));

    if (lockData.packages) {
      for (const [pkgKey, info] of Object.entries(lockData.packages)) {
        if (!pkgKey || !info.version) continue;
        const name = pkgKey.replace(/^.*node_modules\//, '');
        packagesMap.set(`${name}@${info.version}`, { name, version: info.version });
      }
    } else if (lockData.dependencies) {
      const walk = (deps) => {
        for (const [name, info] of Object.entries(deps)) {
          if (info.version) {
            packagesMap.set(`${name}@${info.version}`, { name, version: info.version });
          }
          if (info.dependencies) walk(info.dependencies);
        }
      };
      walk(lockData.dependencies);
    }
    return { source: 'package-lock.json', list: Array.from(packagesMap.values()) };
  }

  if (fs.existsSync(pkgPath)) {
    const pkgData = JSON.parse(fs.readFileSync(pkgPath, 'utf8'));
    const allDeps = { ...pkgData.dependencies, ...pkgData.devDependencies };
    for (const [name, rawVer] of Object.entries(allDeps)) {
      const cleanVer = rawVer.replace(/^[\^~>=<]+/, '');
      packagesMap.set(`${name}@${cleanVer}`, { name, version: cleanVer });
    }
    return { source: 'package.json (Cleaned SemVer)', list: Array.from(packagesMap.values()) };
  }

  throw new Error('Could not find package-lock.json or package.json in current working directory.');
}

function getFixedVersion(vuln, pkgName) {
  const fixedVersions = new Set();
  for (const affected of vuln.affected || []) {
    if (affected.package?.name !== pkgName) continue;
    for (const range of affected.ranges || []) {
      for (const event of range.events || []) {
        if (event.fixed) fixedVersions.add(event.fixed);
      }
    }
  }
  return fixedVersions.size > 0 ? Array.from(fixedVersions).join(', ') : 'Check Advisory';
}

function getSeverity(vuln) {
  if (vuln.database_specific?.severity) return vuln.database_specific.severity;
  if (vuln.severity?.length > 0) return vuln.severity[0].score;
  return 'UNKNOWN';
}

async function scanWithOSV(packages) {
  const BATCH_SIZE = 500;
  const vulnIdsToFetch = new Map();

  for (let i = 0; i < packages.length; i += BATCH_SIZE) {
    const batch = packages.slice(i, i + BATCH_SIZE);
    const queries = batch.map((pkg) => ({
      package: { name: pkg.name, ecosystem: 'npm' },
      version: pkg.version,
    }));

    const res = await fetch('https://api.osv.dev/v1/querybatch', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ queries }),
    });

    if (!res.ok) {
      throw new Error(`OSV API Error: ${res.status} ${res.statusText}`);
    }

    const data = await res.json();
    (data.results || []).forEach((result, idx) => {
      if (!result.vulns || result.vulns.length === 0) return;
      const targetPkg = batch[idx];
      for (const v of result.vulns) {
        if (!vulnIdsToFetch.has(v.id)) {
          vulnIdsToFetch.set(v.id, []);
        }
        vulnIdsToFetch.get(v.id).push(targetPkg);
      }
    });
  }

  const reportRows = [];
  for (const [vulnId, affectedPkgs] of vulnIdsToFetch.entries()) {
    const detailRes = await fetch(`https://api.osv.dev/v1/vulns/${vulnId}`);
    if (!detailRes.ok) continue;
    const detail = await detailRes.json();

    const cveAliases = (detail.aliases || []).filter((id) => id.startsWith('CVE-'));
    const displayCve = cveAliases.length > 0 ? cveAliases.join(', ') : vulnId;

    for (const pkg of affectedPkgs) {
      reportRows.push({
        Package: pkg.name,
        Current_Version: pkg.version,
        CVE_or_Advisory: displayCve,
        Severity: getSeverity(detail),
        Fixed_In: getFixedVersion(detail, pkg.name),
        Summary: (detail.summary || detail.details || '').slice(0, 65).replace(/\n/g, ' ') + '...',
      });
    }
  }

  return reportRows;
}

(async () => {
  try {
    const { source, list } = extractPackages();
    console.log(`Scanning ${list.length} packages (source: ${source}) via OSV.dev API...\n`);

    const findings = await scanWithOSV(list);

    if (findings.length === 0) {
      console.log('No CVEs / GHSAs found in OSV.dev for installed versions.');
      process.exit(0);
    }

    console.log(`Found ${findings.length} vulnerability finding(s):\n`);
    console.table(findings);

    fs.writeFileSync('cve-report.json', JSON.stringify(findings, null, 2));
    console.log('\nFull report written to: cve-report.json');
  } catch (err) {
    console.error('CVE scan error:', err.message);
    process.exit(1);
  }
})();
