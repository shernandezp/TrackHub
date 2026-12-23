/**
* Copyright (c) 2026 Sergio Hernandez. All rights reserved.
*
*  Licensed under the Apache License, Version 2.0 (the "License").
*  You may not use this file except in compliance with the License.
*  You may obtain a copy of the License at
*
*      http://www.apache.org/licenses/LICENSE-2.0
*
*  Unless required by applicable law or agreed to in writing, software
*  distributed under the License is distributed on an "AS IS" BASIS,
*  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
*  See the License for the specific language governing permissions and
*  limitations under the License.
*/

import { readdirSync, readFileSync } from 'node:fs';
import { join, relative } from 'node:path';

const SRC = join(__dirname, '..', '..');

function sources(dir: string, out: string[] = []): string[] {
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const full = join(dir, entry.name);
    if (entry.isDirectory()) {
      if (!/^(__tests__|generated)$/.test(entry.name)) sources(full, out);
    } else if (/\.tsx?$/.test(entry.name)) {
      out.push(full);
    }
  }
  return out;
}

/** Hooks whose body reads `pageSize` but whose dependency list leaves it out. */
function staleHooks(text: string): string[] {
  const found: string[] = [];
  const hook = /\buse(Memo|Callback|Effect|LayoutEffect)(<[^(]*>)?\(/g;
  for (let match = hook.exec(text); match; match = hook.exec(text)) {
    let depth = 1;
    let end = hook.lastIndex;
    for (; end < text.length && depth > 0; end += 1) {
      if (text[end] === '(') depth += 1;
      else if (text[end] === ')') depth -= 1;
    }
    const call = text.slice(hook.lastIndex, end - 1);
    const depsStart = call.lastIndexOf('[');
    if (depsStart < 0 || !/\]\s*$/.test(call)) continue;
    const deps = call.slice(depsStart + 1).replace(/\]\s*$/, '').split(',').map((dep) => dep.trim());
    if (/\bpageSize\b/.test(call.slice(0, depsStart)) && !deps.includes('pageSize')) {
      found.push(`line ${text.slice(0, match.index).split('\n').length}`);
    }
  }
  return found;
}

describe('rows-per-page reaches the query', () => {
  it('every hook that reads pageSize depends on it', () => {
    const stale = sources(SRC)
      .map((file) => [relative(SRC, file), staleHooks(readFileSync(file, 'utf8'))] as const)
      .filter(([, lines]) => lines.length > 0)
      .map(([file, lines]) => `${file}: ${lines.join(', ')}`);
    expect(stale).toEqual([]);
  });
});
