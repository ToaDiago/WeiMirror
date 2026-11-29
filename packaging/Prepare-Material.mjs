// Apache-2.0 upstream modules need explicit relative .js suffixes in browsers.
// No color algorithm is changed. Run after extracting the official npm package.
import fs from 'node:fs/promises';
import path from 'node:path';
async function visit(root){for(const entry of await fs.readdir(root,{withFileTypes:true})){const file=path.join(root,entry.name);if(entry.isDirectory())await visit(file);else if(entry.name.endsWith('.js')){const original=await fs.readFile(file,'utf8');const changed=original.replace(/((?:from\s*|import\s*)['"])(\.{1,2}\/[^'"]+)(['"])/g,(_,prefix,name,end)=>prefix+name+(name.endsWith('.js')?'':'.js')+end);if(changed!==original){await fs.writeFile(file,changed);console.log('Browser ESM suffix:',file)}}}}
await visit(path.resolve(process.argv[2]||'ui/vendor/material'));
