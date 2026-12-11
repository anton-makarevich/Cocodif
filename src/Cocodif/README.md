# Cocodif

Diff-coverage reporter for .NET. Parses OpenCover or Cobertura XML coverage reports, computes patch coverage for lines changed in a diff, and emits Markdown and/or JSON reports.

## Install

```bash
dotnet tool install --global Sanet.Cocodif
```

## Usage

```bash
# Patch coverage from a unified diff (recommended)
git diff --merge-base origin/main --unified=0 > changes.diff
Cocodif -c coverage.xml --diff changes.diff -o report.md

# Or let Cocodif run git diff for you
Cocodif -c coverage.xml --base origin/main -o report.md

# Whole-file fallback when no hunk data is available
Cocodif -c coverage.xml -f changed-files.txt -o report.md
```

### Options

| Option | Alias | Description |
|--------|-------|-------------|
| `--coverage` | `-c` | One or more paths to coverage XML files (OpenCover or Cobertura). Multiple inputs are merged. |
| `--changed-files` | `-f` | Path to a file containing changed file paths, one per line. Paths are combined with those from the diff; files without hunk data use whole-file coverage. |
| `--diff` | | Path to a unified diff file (for example `git diff --unified=0`). Enables line-level patch coverage. |
| `--base` | | Git ref to diff against. Cocodif runs `git diff --merge-base <ref> HEAD` from the repository root (resolved automatically when `--root` is omitted); only committed changes are included. |
| `--format` | | `opencover`, `cobertura`, or `auto` (default: `auto`). Auto-detects from XML root element. |
| `--root` | | Root for normalizing absolute coverage paths and for rebasing `--base` diff paths (defaults to the git repository root, or the current directory without `--base`). |
| `--include` | | Glob pattern for files to include (default: `**/*`). |
| `--exclude` | | Glob pattern for files to exclude (default: `**/obj/**,**/bin/**`). |
| `--title` | | Report title (default: `Coverage Report`). |
| `--output-format` | | `markdown`, `json`, or `both` (default: `markdown`). |
| `--output` | `-o` | Output file path(s). If omitted, writes to stdout. |
| `--fail-under` | | Fail with exit code 1 if overall diff-coverage % is below this threshold. |

At least one of `--changed-files`, `--diff`, or `--base` is required. `--diff` and `--base` are mutually exclusive.

### Coverage scope

- With `--diff` or `--base`, coverage is computed only over **instrumented lines added/modified by the diff** (patch coverage). Changed lines without coverage instrumentation, such as comments or blank lines, are excluded from the denominator.
- Without hunk data, Cocodif keeps the previous whole-file behaviour but labels affected rows `whole file` in Markdown and `whole-file` in JSON, and prints an explicit note. The report never presents whole-file numbers as patch coverage.

### Exit Codes

| Code | Meaning |
|------|---------|
| 0 | Success |
| 1 | General error, or coverage below `--fail-under` threshold |
| 2 | Invalid argument |
| 3 | File not found |

### Examples

**Multi-module merge:**
```bash
Cocodif -c core.xml -c api.xml --diff changes.diff --output both --output-format both
```

**JSON output for CI scripting:**
```bash
Cocodif -c coverage.xml --base origin/main --output-format json -o report.json
```

**Fail build on low coverage:**
```bash
Cocodif -c coverage.xml --diff changes.diff --fail-under 80
```

### Output Formats

**Markdown** — per-file table with scope, changed line count, uncovered line numbers, coverage %, and a summary section. Whole-file fallback rows are explicitly labelled.

**JSON** — structured data with per-file entries (`scope`, `changedLines`, `uncoveredLines`, coverage) and overall totals, suitable for programmatic consumption.

## License

MIT
