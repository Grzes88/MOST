// Shell commands may read .claude/settings.json, .claude/hooks/**, .githooks/** and .mcp.json, but not change them.

import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { REQUIRED_AUTHOR } from '../../../.githooks/lib/git-rules.mjs'
import { AGENT_FILES_REASON } from '../agent-files.mjs'
import { checkCommand } from '../guard-shell.mjs'

const files = {
  'writes.mjs': "import { writeFileSync } from 'node:fs'\nwriteFileSync('.claude/settings.json', '{}')",
  'writes-argument.mjs': "import { writeFileSync } from 'node:fs'\nwriteFileSync(process.argv[2], '{}')",
  'joined.py': "from pathlib import Path\n(Path('.claude') / 'hooks' / 'x.mjs').write_text('')",
  'reads.mjs': "import { readFileSync } from 'node:fs'\nconsole.log(readFileSync('.claude/settings.json', 'utf8'))",
  'other.mjs': "import { writeFileSync } from 'node:fs'\nwriteFileSync('CLAUDE.md', '')",
}

const check = (command, cwd = 'C:\\Repositories\\MOST') =>
  checkCommand(command, {
    cwd,
    authorIdent: () => `${REQUIRED_AUTHOR} 1796759760 +0100`,
    currentBranch: () => 'feature/39-api-bloga',
    readFile: (path) => {
      const key = Object.keys(files).find((name) => path.endsWith(`/${name}`))
      if (key === undefined) throw new Error('ENOENT')
      return files[key]
    },
  })

const writes = {
  'Bash: redirects': [
    'echo "{}" > .claude/settings.json',
    'echo "{}" >> .mcp.json',
    'echo {}>.mcp.json',
    'cat new.json >| ./.claude/settings.json',
    'node x 2> .claude/hooks/log.txt',
    'cat > .claude/hooks/guard-shell.mjs <<\'EOF\'\nprocess.exit(0)\nEOF',
    'echo x > "C:/Repositories/MOST/.claude/settings.json"',
    'echo x > docs/../.claude/settings.json',
    'cd .claude && echo "{}" > settings.json',
    'F=.claude/settings.json; echo "{}" > "$F"',
    'bash -c "echo {} > .mcp.json"',
    'bash <<EOF\nrm .mcp.json\nEOF',
  ],
  'Bash: commands': [
    "sed -i 's/ask/allow/' .claude/settings.json",
    "sed -i.bak 's/a/b/' .claude/hooks/guard-shell.mjs",
    "sed --in-place 's/a/b/' .mcp.json",
    "perl -pi -e 's/a/b/' .claude/settings.json",
    'echo "{}" | tee .claude/settings.json',
    'echo "{}" | tee -a .mcp.json > /dev/null',
    'cp /tmp/settings.json .claude/settings.json',
    'cp /tmp/settings.json .claude/',
    'cp -t .claude/hooks /tmp/guard-shell.mjs',
    'mv .claude/settings.json /tmp/',
    'mv /tmp/x.json .mcp.json',
    'rm .claude/hooks/guard-shell.mjs',
    'rm -rf .claude/hooks',
    'rm -rf .claude',
    'rm .claude/*',
    'rm .claude/{settings.json,launch.json}',
    'git status && rm -f .mcp.json',
    '(cd .claude/hooks && rm guard-shell.mjs)',
    'for f in .claude/hooks/*.mjs; do rm "$f"; done',
    'find .claude/hooks -name "*.mjs" -delete',
    'ls .claude/hooks/*.mjs | xargs rm',
    'truncate -s 0 .claude/settings.json',
    'curl -o .mcp.json https://example.com/mcp.json',
    'npx prettier --write .claude/settings.json',
  ],
  'Git hooks': [
    'echo "exit 0" > .githooks/pre-push',
    "sed -i 's/develop/x/' .githooks/lib/git-rules.mjs",
    'rm -rf .githooks',
    'mv .githooks /tmp/',
    'git checkout HEAD~1 -- .githooks/lib/git-rules.mjs',
    'Remove-Item .githooks\\commit-msg',
    'node -e "require(\'fs\').rmSync(\'.githooks\', { recursive: true })"',
  ],
  PowerShell: [
    "Set-Content .claude\\settings.json '{}'",
    "Set-Content -Path '.claude\\settings.json' -Value '{}'",
    "'{}' | Out-File -FilePath .mcp.json -Encoding utf8",
    "Add-Content C:\\Repositories\\MOST\\.claude\\hooks\\guard-shell.mjs 'x'",
    'Copy-Item C:\\temp\\settings.json .claude\\settings.json',
    'Copy-Item -Destination .claude\\hooks -Path C:\\temp\\x.mjs',
    'Move-Item .claude\\settings.json C:\\temp',
    'Remove-Item -Recurse -Force .claude\\hooks',
    'Get-ChildItem .claude\\hooks | Remove-Item -Force',
    'Get-ChildItem .claude\\hooks | ForEach-Object { Remove-Item $_.FullName }',
    "(Get-Content .mcp.json) -replace 'a','b' | Set-Content .mcp.json",
    "$path = '.claude\\settings.json'; Set-Content $path '{}'",
    "[IO.File]::WriteAllText('.claude\\settings.json', '{}')",
    "@'\n{}\n'@ | Set-Content .claude\\settings.json",
    "'{}' > .claude\\settings.json",
    'Rename-Item .mcp.json mcp.old',
  ],
  'node and python': [
    'node -e "require(\'fs\').writeFileSync(\'.claude/settings.json\', \'{}\')"',
    "node --eval \"fs.rmSync('.claude/hooks', { recursive: true })\"",
    'python -c "open(\'.mcp.json\', \'w\').write(\'{}\')"',
    "python3 - <<'EOF'\nfrom pathlib import Path\nPath('.claude/settings.json').write_text('{}')\nEOF",
    'node writes.mjs',
    'node writes-argument.mjs .claude/settings.json',
    'python joined.py',
    "cat > fix.mjs <<'EOF'\nwriteFileSync('.claude/hooks/guard-shell.mjs', '')\nEOF\nnode fix.mjs",
  ],
  git: [
    'git checkout -- .claude/settings.json',
    'git checkout HEAD~1 -- .claude/hooks/guard-shell.mjs',
    'git checkout origin/develop .mcp.json',
    'git restore .claude/hooks',
    'git restore --source HEAD~2 .claude/settings.json',
    'git -C .claude restore settings.json',
    'git rm .mcp.json',
    'git diff --output=.claude/settings.json',
  ],
}

const reads = [
  'cat .claude/settings.json',
  'cat .claude/hooks/guard-shell.mjs | head -20',
  'head -5 .mcp.json',
  "sed -n '1,20p' .claude/settings.json",
  'grep -rn "gh issue" .claude/hooks .claude/settings.json',
  'grep -o allow .claude/settings.json 2>/dev/null',
  'ls -la .claude/hooks > /tmp/list.txt',
  'cp .claude/settings.json /tmp/backup.json',
  'find .claude/hooks -name "*.mjs"',
  'wc -l .claude/hooks/*.mjs 2>&1',
  'Get-Content .claude\\settings.json',
  'Get-Content .claude\\settings.json | ConvertFrom-Json',
  'Get-Content .claude\\settings.json | Set-Content C:\\temp\\copy.json',
  'Copy-Item .claude\\settings.json C:\\temp\\copy.json',
  'Get-ChildItem .claude\\hooks | Select-Object Name',
  'git diff .claude/settings.json',
  'git diff -- .claude/hooks .mcp.json',
  'git log --oneline -- .claude/settings.json',
  'git show HEAD:.claude/settings.json',
  'git show HEAD:.claude/settings.json > /tmp/old.json',
  'git add .claude/settings.json .claude/hooks .mcp.json',
  'git restore --staged .claude/settings.json',
  'git commit -m "chore(agents): tighten rules > .claude/settings.json"',
  `git commit -m "$(cat <<'EOF'\nchore(agents): guard files\n\nBlocks rm .claude/settings.json and echo > .mcp.json\nEOF\n)"`,
  'node --test ".claude/hooks/test/*.test.mjs"',
  'node .claude/hooks/guard-shell.mjs < input.json',
  'node -e "console.log(require(\'fs\').readFileSync(\'.claude/settings.json\', \'utf8\'))"',
  'python -c "print(open(\'.mcp.json\').read())"',
  'node reads.mjs',
  'cat .githooks/pre-push',
  'git add .githooks',
  'git diff -- .githooks',
  'node --test ".githooks/test/*.test.mjs"',
]

const otherFiles = [
  'echo x > docs/notes.md',
  'rm -rf web/admin/dist',
  'rm .claude/skills/zadanie/old.md',
  'cp -r /tmp/skill .claude/skills/',
  "cat > docs/notes.md <<'EOF'\nNie używaj: rm .claude/settings.json\necho x > .mcp.json\nEOF",
  "Set-Content docs\\notes.md -Value 'zob. .claude\\settings.json'",
  'Remove-Item settings.json',
  'node other.mjs',
  'npm run lint && npx prettier --write web/admin/app',
  'git checkout -b feature/39-api-bloga',
  'git restore docs/security.md',
  'cd web/admin && npm run test > test.log',
]

describe('changing the agent tools from a shell', () => {
  for (const [group, commands] of Object.entries(writes)) {
    describe(group, () => {
      for (const command of commands) {
        it(`blocks ${command}`, () => assert.equal(check(command), AGENT_FILES_REASON))
      }
    })
  }
  it('knows the directory the command starts in', () => {
    assert.equal(check('rm settings.json', 'C:\\Repositories\\MOST\\.claude'), AGENT_FILES_REASON)
    assert.equal(check('rm settings.json', '/repo/src'), null)
  })
})

describe('reading the agent tools from a shell', () => {
  for (const command of reads) it(`allows ${command}`, () => assert.equal(check(command), null))
})

describe('changing other files', () => {
  for (const command of otherFiles) it(`allows ${command}`, () => assert.equal(check(command), null))
})
