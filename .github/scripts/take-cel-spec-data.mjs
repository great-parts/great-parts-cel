#!/usr/bin/env node
// Fills tests/cel-spec/ with the data of the cel-spec suite from clones of its two repositories (docs/design/conformance.md,
// "Data and build"). The pinned copy and the nightly run on the main branches are both made by this script, so they are built alike.
//
//   node .github/scripts/take-cel-spec-data.mjs --data <clone of cel-conformance> --language <clone of cel-spec>
//     [--data-commit <commit>] [--language-commit <commit>]
//
// Without a commit, HEAD of the clone is taken. The files are read from the objects of the commit, so the working tree of a clone and
// its line end conversion do not matter, and the clones are not changed. tests/cel-spec/ is removed first. COMMIT gets the full SHA of
// the commit of cel-conformance, LANGUAGE_COMMIT that of cel-spec. No npm dependencies.

import { execFileSync } from 'node:child_process';
import { mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const args = process.argv.slice(2);
const option = (name) => {
  const i = args.indexOf(name);
  return i >= 0 ? args[i + 1] : undefined;
};

const dataClone = option('--data');
const languageClone = option('--language');
if (!dataClone || !languageClone) {
  console.error('Usage: take-cel-spec-data.mjs --data <clone> --language <clone> [--data-commit <commit>] [--language-commit <commit>]');
  process.exit(2);
}

const git = (clone, ...arguments_) => execFileSync('git', ['-C', clone, ...arguments_], { maxBuffer: 1 << 28 });
const resolve = (clone, revision) => git(clone, 'rev-parse', '--verify', '--end-of-options', `${revision}^{commit}`).toString().trim();
const dataCommit = resolve(dataClone, option('--data-commit') ?? 'HEAD');
const languageCommit = resolve(languageClone, option('--language-commit') ?? 'HEAD');
// The files of a directory with the extension. A directory that has none, because it moved, is an error: the copy would be a suite
// without cases, and a run of it would pass.
const list = (clone, commit, directory, extension) => {
  const files = git(clone, 'ls-tree', '-r', '--name-only', commit, '--', directory).toString().split('\n').filter((f) => f.endsWith(extension));
  if (files.length === 0) {
    console.error(`No ${extension} file in ${directory} of commit ${commit}`);
    process.exit(1);
  }

  return files;
};

// From cel-conformance: the test files, the protos of the test messages and of the suite format, and the licence.
const dataFiles = [
  ...list(dataClone, dataCommit, 'tests/simple/testdata', '.textproto'),
  ...list(dataClone, dataCommit, 'proto/cel/expr/conformance/proto2', '.proto'),
  ...list(dataClone, dataCommit, 'proto/cel/expr/conformance/proto3', '.proto'),
  'proto/cel/expr/conformance/test/simple.proto',
  'LICENSE',
];

// From cel-spec: the protos of the language and the language definition.
const languageFiles = [
  'proto/cel/expr/checked.proto',
  'proto/cel/expr/eval.proto',
  'proto/cel/expr/syntax.proto',
  'proto/cel/expr/value.proto',
  'doc/langdef.md',
];

const target = fileURLToPath(new URL('../../tests/cel-spec', import.meta.url));
rmSync(target, { recursive: true, force: true });
const write = (file, content) => {
  const path = join(target, file);
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, content);
};
for (const file of dataFiles) write(file, git(dataClone, 'cat-file', 'blob', `${dataCommit}:${file}`));
for (const file of languageFiles) write(file, git(languageClone, 'cat-file', 'blob', `${languageCommit}:${file}`));
write('COMMIT', `${dataCommit}\n`);
write('LANGUAGE_COMMIT', `${languageCommit}\n`);
console.log(`cel-conformance ${dataCommit.slice(0, 7)}, cel-spec ${languageCommit.slice(0, 7)}: ${dataFiles.length + languageFiles.length} files`);
