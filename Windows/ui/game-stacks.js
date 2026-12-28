// Index catalog entries without changing their IDs, paths or save locations.
function gameStacks(games) {
  const sets = new Map(),
    roles = new Map(),
    discs = new Map(),
    lists = new Map(),
    packages = [];
  function add(map, key, value) {
    if (!map.has(key)) map.set(key, []);
    map.get(key).push(value);
  }
  function link(parts) {
    if (parts.length > 1) for (const p of parts) sets.set(p.g.id, parts);
  }

  // Only the disc number may differ. Preserve platform, parent path, region
  // and revision even when a frontend has removed them from the display name.
  const marker =
    /(^|[ ._\-()[\]])(?:disc|disk|cd)[ ._#-]*0*([1-9]\d?)(?:[ ._-]*of[ ._-]*0*[1-9]\d?)?(?=$|[ ._\-()[\]])/i;
  const strip = (s) =>
    s
      .replace(marker, '$1')
      .replace(/\(\s*\)|\[\s*\]/g, '')
      .replace(/^[\s._-]+|[\s._-]+$/g, '')
      .replace(/[\s_]+/g, ' ');
  const discKey = (platform, dir, title) =>
    JSON.stringify([platform, dir.join('/'), title.toLowerCase()]);
  function disc(g, dir, stem, ext) {
    if (/(?:^|[\W_])track[ ._-]*\d/i.test(stem)) return;
    if (ext === 'm3u') {
      add(lists, discKey(g.platform, dir, strip(stem)), {
        g,
        role: 'playlist',
        number: 0,
        title: strip(g.name),
      });
      return;
    }
    const folder = dir.at(-1) || '',
      fileTag = marker.exec(stem),
      folderTag = marker.exec(folder);
    const tag = fileTag || folderTag || marker.exec(g.name);
    if (!tag || (folderTag && +folderTag[2] !== +tag[2])) return;
    const base = strip(fileTag || folderTag ? stem : g.name);
    if (folderTag) {
      dir.pop();
      const parent = strip(folder);
      if (parent && parent.toLowerCase() !== base.toLowerCase()) dir.push(parent);
    }
    const title = strip(g.name) || base || dir.at(-1);
    if (!title) return;
    const key = discKey(g.platform, dir, base);
    add(discs, key, { g, role: 'disc', number: +tag[2], title });
  }

  // Work on the low 13 bits only. A full 16-digit hex ID is not a safe JS
  // integer. A patch uses offset 800, and add-on IDs occupy the next block.
  const titleID = /(?:^|[^a-f\d])(01[a-f\d]{14})(?![a-f\d])/i;
  const extension = /^(nsp|nsz|xci|xcz|ncz)$/;
  const tag = /(?:^|[\s._([\]-])(updates?|upd|patch|dlcs?|add[ -]?on)(?=$|[\s._\-\])#\d])/i;
  const trim = (s) => s.replace(/^[\s._\-+]+|[\s._\-+]+$/g, '').replace(/[_\s]+/g, ' ');
  const normalize = (s) =>
    trim(s)
      .normalize('NFKC')
      .toLowerCase()
      .replace(/[’']/g, '')
      .replace(/[\s._-]+/g, ' ');
  function packageInfo(g, dir, stem, ext) {
    const id = titleID.exec(stem)?.[1].toLowerCase();
    const tail = id ? parseInt(id.slice(-4), 16) : 0,
      offset = tail & 0x1fff;
    const family = id && id.slice(0, -4) + (tail - offset).toString(16).padStart(4, '0');
    const bundle = /\+\s*(?:v?\d|upd|dlc)/i.test(stem);
    const type = bundle ? null : tag.exec(stem);
    const folder = /^(?:\d+\s+)?(dlcs?|updates?|patches|add[ -]?ons?)$/i.exec(dir.at(-1) || '');
    const hint = (type?.[1] || folder?.[1] || '').toLowerCase();
    // Leave a title like "Patch Quest" alone. A bare leading label needs
    // version/number syntax or a matching package directory.
    const marked =
      type && (type.index > 0 || /^[[(]|^(?:upd(?:ate)?|patch|dlc)[ ._-]*(?:v?\d|$)/i.test(stem));
    let role = 'base';
    if (id && offset === 0x800) role = 'update';
    else if (id && offset >= 0x1000) role = 'dlc';
    else if (!bundle && (marked || (!id && folder))) role = /^(dlc|add)/.test(hint) ? 'dlc' : 'update';
    const version = stem.match(/(?:^|[\s._\[(+-])(v\d+(?:\.\d+)*)\b/i)?.[1] || '';
    let title = stem
      .replace(/[\[(]01[a-f\d]{14}[\])]/gi, '')
      .replace(/01[a-f\d]{14}/gi, '')
      .replace(/[\[(](?:v?\d+(?:\.\d+)*(?:\s*[GM]B)?|base(?: game)?|ns[pz]|xc[iz]|us|eu|jp)[\])]/gi, '');
    const label = tag.exec(title);
    if (role !== 'base' && label) title = title.slice(0, label.index).replace(/[\[(]\s*$/, '');
    title = trim(title.replace(/(?:^|[\s._-])(?:base(?: game)?|v\d+(?:\.\d+)*)$/i, ''));
    if (folder) dir.pop();
    if (!title) title = trim((dir.at(-1) || '').replace(/\[.*$/, ''));
    if (!title) title = g.name;
    const pkg = {
      g,
      role,
      title,
      version,
      ext,
      family,
      dir: dir.join('/'),
      name: normalize(title),
      inFolder: !!folder,
    };
    if (role !== 'base') roles.set(g.id, role);
    packages.push(pkg);
  }
  for (const g of games) {
    if (g.kind !== 'rom') continue;
    const dir = (g.path || '').split(/[\\/]/),
      file = dir.pop(),
      ext = file.split('.').pop().toLowerCase();
    const stem = file.replace(/\.[^.]+$/, '');
    if (g.platform === 'Switch' && extension.test(ext)) packageInfo(g, dir, stem, ext);
    else disc(g, dir, stem, ext);
  }
  for (const [key, parts] of discs) {
    if (parts.length < 2 || new Set(parts.map((d) => d.number)).size !== parts.length) continue;
    parts.sort((a, b) => a.number - b.number);
    const playlist = lists.get(key);
    if (playlist?.length === 1) parts.unshift(playlist[0]);
    link(parts);
  }

  // Prefer an exact title ID across folders. Only fall back to a unique
  // base with the same normalized name, or a single base in an add-on folder.
  const groups = new Map(),
    names = new Map(),
    folders = new Map();
  const attach = (key, p) => add(groups, key, p);
  // Index each distinct base once. Narrow ambiguous matches on a separate set.
  const empty = new Set();
  function remember(map, key, base) {
    if (!map.has(key)) map.set(key, new Set());
    map.get(key).add(base);
  }
  function base(p, key) {
    attach(key, p);
    if (p.name) remember(names, p.name, key);
    remember(folders, p.dir, key);
  }
  for (const p of packages) if (p.role === 'base' && p.family) base(p, p.family);
  for (const p of packages)
    if (p.role === 'base' && !p.family) {
      const same = [...(names.get(p.name) || empty)].filter((k) =>
        groups.get(k).some((other) => other.family && other.dir === p.dir)
      );
      base(p, same.length === 1 ? same[0] : p.g.id);
    }
  const orphans = new Map();
  for (const p of packages) {
    if (p.role === 'base') continue;
    if (p.family && groups.has(p.family)) {
      attach(p.family, p);
      continue;
    }
    let candidates = names.get(p.name) || empty;
    const local = folders.get(p.dir) || empty;
    if (candidates.size !== 1) {
      const nearby = [...candidates].filter((k) => local.has(k));
      if (nearby.length) candidates = new Set(nearby);
      else if (
        !candidates.size &&
        p.inFolder &&
        local.size === 1 &&
        !/^(?:switch|nintendo switch|roms|games)$/i.test(p.dir.split('/').pop())
      )
        candidates = local;
    }
    const key = candidates.values().next().value;
    if (candidates.size === 1 && (!p.family || !groups.get(key)[0].family)) attach(key, p);
    else if (p.family) add(orphans, p.family, p);
  }
  const priority = (p) =>
    p.role === 'base' ? (/^(nsp|xci)$/.test(p.ext) ? 0 : 1) : p.role === 'update' ? 2 : 3;
  for (const parts of [...groups.values(), ...orphans.values()]) {
    parts.sort(
      (a, b) =>
        priority(a) - priority(b) || a.g.path.localeCompare(b.g.path, undefined, { numeric: true })
    );
    link(parts);
  }
  return { sets, roles };
}
