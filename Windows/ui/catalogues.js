// The catalogues return metadata. Only the native host handles keys and image downloads.
const catalogues = (() => {
  const repos = {
    'Game Boy': 'Nintendo_-_Game_Boy',
    'Game Boy Color': 'Nintendo_-_Game_Boy_Color',
    'Game Boy Advance': 'Nintendo_-_Game_Boy_Advance',
    GameCube: 'Nintendo_-_GameCube',
    'Nintendo 64': 'Nintendo_-_Nintendo_64',
    PlayStation: 'Sony_-_PlayStation',
    Wii: 'Nintendo_-_Wii',
    'Wii U': 'Nintendo_-_Wii_U',
    NES: 'Nintendo_-_Nintendo_Entertainment_System',
    SNES: 'Nintendo_-_Super_Nintendo_Entertainment_System',
    'Nintendo DS': 'Nintendo_-_Nintendo_DS',
    'Nintendo 3DS': 'Nintendo_-_Nintendo_3DS',
    'PlayStation 2': 'Sony_-_PlayStation_2',
    'PlayStation 3': 'Sony_-_PlayStation_3',
    'PlayStation 4': 'Sony_-_PlayStation_4',
    PSP: 'Sony_-_PlayStation_Portable',
    Genesis: 'Sega_-_Mega_Drive_-_Genesis',
    'Master System': 'Sega_-_Master_System_-_Mark_III',
    'Game Gear': 'Sega_-_Game_Gear',
    Dreamcast: 'Sega_-_Dreamcast',
    Saturn: 'Sega_-_Saturn',
    Arcade: 'MAME',
    'Neo Geo': 'SNK_-_Neo_Geo',
    Xbox: 'Microsoft_-_Xbox',
    'Xbox 360': 'Microsoft_-_Xbox_360',
    'Atari 2600': 'Atari_-_2600',
    'Atari 7800': 'Atari_-_7800',
    'PC Engine': 'NEC_-_PC_Engine_-_TurboGrafx_16',
    'Virtual Boy': 'Nintendo_-_Virtual_Boy',
    Amiga: 'Commodore_-_Amiga',
    DOS: 'DOS',
    'PS Vita': 'Sony_-_PlayStation_Vita',
    '32X': 'Sega_-_32X',
    'Sega CD': 'Sega_-_Mega-CD_-_Sega_CD',
    'Neo Geo Pocket': 'SNK_-_Neo_Geo_Pocket',
    WonderSwan: 'Bandai_-_WonderSwan',
    'Atari Jaguar': 'Atari_-_Jaguar',
    'Atari Lynx': 'Atari_-_Lynx',
    'Atari 5200': 'Atari_-_5200',
    ColecoVision: 'Coleco_-_ColecoVision',
    Intellivision: 'Mattel_-_Intellivision',
    'Channel F': 'Fairchild_-_Channel_F',
    'Commodore 64': 'Commodore_-_64',
    'ZX Spectrum': 'Sinclair_-_ZX_Spectrum',
  };
  const variants = {
    fds: 'Nintendo_-_Family_Computer_Disk_System',
    wsc: 'Bandai_-_WonderSwan_Color',
    ngc: 'SNK_-_Neo_Geo_Pocket_Color',
    ngpc: 'SNK_-_Neo_Geo_Pocket_Color',
    dsi: 'Nintendo_-_Nintendo_DSi',
    ndd: 'Nintendo_-_Nintendo_64DD',
    sgx: 'NEC_-_PC_Engine_SuperGrafx',
    sg: 'Sega_-_SG-1000',
  };
  const ids = {
    'Game Boy': 9,
    'Game Boy Color': 10,
    'Game Boy Advance': 12,
    NES: 3,
    SNES: 4,
    'Nintendo 64': 14,
    'Nintendo DS': 15,
    'Nintendo 3DS': 17,
    GameCube: 13,
    Wii: 16,
    'Wii U': 18,
    Genesis: 1,
    'Master System': 2,
    'Game Gear': 21,
    Dreamcast: 23,
    Saturn: 22,
    PlayStation: 57,
    'PlayStation 2': 58,
    'PlayStation 3': 59,
    PSP: 61,
    'Atari 2600': 26,
    'PC Engine': 31,
    Xbox: 32,
    'Xbox 360': 33,
    'PlayStation 4': 60,
    'PS Vita': 62,
    Switch: 225,
    'Virtual Boy': 11,
    'Atari 5200': 40,
    'Atari 7800': 41,
    'Atari Jaguar': 27,
    'Atari Lynx': 28,
    '32X': 19,
    'Sega CD': 20,
    'Commodore 64': 66,
    Amiga: 64,
    'ZX Spectrum': 76,
    WonderSwan: 45,
    ColecoVision: 48,
    Intellivision: 115,
  };
  const sourceNames = {
    libretro: 'Libretro',
    screen: 'ScreenScraper',
    grid: 'SteamGridDB',
    steam: 'Steam',
  };
  const repository = (g) =>
    variants[
      String(g.path || '')
        .split('.')
        .pop()
        .toLowerCase()
    ] || repos[g.platform];
  const stem = (g) =>
    String(g.path || '')
      .split(/[\\/]/)
      .pop()
      .replace(/\.[^.]+$/, '')
      .replace(/[&*/:"<>?\\|]/g, '_');
  const normal = (s) =>
    String(s || '')
      .replace(/[™®©]/g, '')
      .normalize('NFKD')
      .replace(/\p{M}/gu, '')
      .toLowerCase()
      .replace(/[^\p{L}\p{N}]+/gu, ' ')
      .trim();
  const cleaned = (s) =>
    normal(
      String(s)
        .replace(
          /\[[^\]]+\]|\((?:(?:USA|U|Europe|Japan|World|En|Rev|CGB|SGB|Germany|France|Australia|Canada|UK|Asia|Korea|Brazil|Spain|Italy|Disc|Disk)\b|v\d)[^)]*\)/gi,
          ''
        )
        .trim()
        .replace(/^(.+?),\s*(The|A)(?= - |$)/i, '$2 $1')
    );
  // Match locally. A player's edited search takes precedence over file hints.
  function exactLabel(map, g, term) {
    if (term !== g.name) return;
    const stems = [g.originalRom && stem({ path: g.originalRom }), stem(g)].filter(Boolean);
    for (const raw of stems) {
      const label = raw.replace(/(?:[ _-]ap[ _-]?(?:fix|patched)|\s+\(AP Fix\))$/i, '').trim();
      const options = map.get(cleaned(label)) || [];
      const exact = options.find((n) => n.toLowerCase() === label.toLowerCase());
      if (exact) return exact;
      // An initial version may have no version suffix in the catalogue.
      const base = label.replace(/\s+\(v1\.0+\)$/i, '');
      if (base !== label) {
        const first = options.find((n) => n.toLowerCase() === base.toLowerCase());
        if (first) return first;
      }
    }
  }
  const revision = (s) => s.match(/\(Rev\.?\s*([a-z0-9]+)\)/i)?.[1].toLowerCase() || '';
  const region = (s) =>
    s
      .match(
        /\((USA|Europe|Japan|World|Australia|Canada|Asia|Korea|Brazil|Italy|Germany|France|UK|Spain|China|Taiwan)[,)]/i
      )?.[1]
      .toLowerCase() || '';
  const version = (s) => s.match(/\((v\d+(?:\.\d+)*)\)/i)?.[1].toLowerCase() || '';
  function compatible(names, g) {
    const current = stem(g),
      original = g.originalRom ? stem({ path: g.originalRom }) : '';
    const area = region(original) || region(current),
      rev = revision(original) || revision(current);
    const release = version(original) || version(current);
    if (!area && !rev && !release) return names;
    return names.filter(
      (n) =>
        revision(n) === rev &&
        version(n) === release &&
        (!area ||
          [...n.matchAll(/\(([^()]*)\)/g)].some((tag) =>
            tag[1].toLowerCase().split(/,\s*/).includes(area)
          ))
    );
  }
  const indexCache = new Map();
  const sources = (g, saved, slot = 'art') => [
    ...(slot === 'art' && repository(g) ? ['libretro'] : []),
    ...(saved.includes('screen') ? ['screen'] : []),
    ...(slot !== 'desc' && saved.includes('grid') ? ['grid'] : []),
    ...(slot !== 'logo' ? ['steam'] : []),
  ];
  async function index(repo, request) {
    if (!indexCache.has(repo)) {
      const loading = request('index', { value: repo })
        .then((list) => {
          const map = new Map();
          for (const label of list) {
            const k = cleaned(label);
            if (!map.has(k)) map.set(k, []);
            map.get(k).push(label);
          }
          if (!map.size) indexCache.delete(repo);
          return map;
        })
        .catch((e) => {
          indexCache.delete(repo);
          throw e;
        });
      if (indexCache.size >= 8) indexCache.delete(indexCache.keys().next().value);
      indexCache.set(repo, loading);
    }
    return indexCache.get(repo);
  }
  async function matches(source, g, term, request, auto = false) {
    if (source !== 'libretro' && term === g.name && g.kind === 'rom') {
      term = term
        .replace(
          /(?:\s+\((?:v\d+(?:\.\d+)*(?:\+\d+DLC)?|AP Fix|Patched|NDSi Enhanced|SGB Enhanced|CGB\+SGB Enhanced|GB Compatible)\))+$/i,
          ''
        )
        .trim();
      if (source === 'steam') term = term.replace(/\s+-\s+/g, ' ');
    }
    const key = normal(term);
    if (!key || /^(?:[A-Za-z]:[\\/]|[\\/]{1,2})/.test(term.trim())) return [];
    if (source === 'libretro') {
      const repo = repository(g),
        map = await index(repo, request),
        target = cleaned(term);
      if (!target) return [];
      let names = [...(map.get(target) || [])];
      if (
        !names.length &&
        term === g.name &&
        g.platform === 'Game Boy Advance' &&
        /^pokemon (?:firered|leafgreen|ruby|sapphire|emerald)$/.test(target)
      )
        names = [...(map.get(target + ' version') || [])];
      const exact = exactLabel(map, g, term);
      if (exact) names = auto ? [exact] : [exact, ...names.filter((n) => n !== exact)];
      else if (term === g.name) {
        const selected = compatible(names, g);
        if (auto) names = selected;
        else if (selected.length === 1)
          names = [selected[0], ...names.filter((n) => n !== selected[0])];
      }
      if (!auto && names.length < 12)
        for (const [k, items] of map) {
          if (k !== target && k.includes(target)) names.push(...items);
          if (names.length >= 12) break;
        }
      return (auto && names.length !== 1 ? [] : names.slice(0, 18)).map((name) => ({
        name,
        repo,
        source,
      }));
    }
    if (source === 'steam' && g.steam && /^[0-9]+$/.test(g.steam) && auto)
      return [{ id: String(g.steam), name: g.name, source }];
    const system =
      source === 'screen' ? String(/\.wsc$/i.test(g.path) ? 46 : ids[g.platform] || '') : '';
    const rows = await request(source, { term, value: system });
    let options = Array.isArray(rows)
      ? rows
          .filter(
            (r) => r?.name && /^[0-9]+$/.test(r.id) && (!system || String(r.system) === system)
          )
          .map((r) => ({ ...r, id: String(r.id), source }))
      : [];
    if (!auto) return options.slice(0, 16);
    const exact = options.filter((r) =>
      [r.name, ...(r.names || [])].some((name) => normal(name) === key)
    );
    return exact.length === 1 ? exact : [];
  }
  async function choices(row, slot, request) {
    const { id: value, source } = row;
    if (source === 'libretro') return [{ source, repo: row.repo, url: row.name }];
    if (source === 'steam') {
      const detail = await request('info', { value });
      const desc = String(detail.short_description || '').slice(0, 2400);
      if (slot === 'desc') return desc ? [{ source, desc }] : [];
      const urls =
        slot === 'banner'
          ? [detail.background_raw, detail.background, detail.screenshots?.[0]?.path_full]
          : [
              'https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/' +
                value +
                '/library_600x900.jpg',
              detail.header_image,
              detail.capsule_image,
            ];
      return [...new Set(urls.filter(Boolean))].map((url) => ({ source, url, desc }));
    }
    if (source === 'screen') {
      const desc = String(row.desc || '').slice(0, 2400);
      if (slot === 'desc') return desc ? [{ source, desc }] : [];
      const types = {
        art: ['box-2D', 'box-3D'],
        banner: ['fanart', 'ss', 'sstitle'],
        logo: ['wheel-hd', 'wheel', 'marquee'],
      }[slot];
      const rank = (m) =>
        types.indexOf(m.type) * 10 + ({ us: 0, wor: 1, eu: 2, jp: 3 }[m.region] ?? 4);
      return (row.media || [])
        .filter((m) => types.includes(m.type))
        .sort((a, b) => rank(a) - rank(b))
        .slice(0, 10)
        .map((m) => ({ source, value, url: m.type + (m.region ? '-' + m.region : ''), desc }));
    }
    const entries = await request({ art: 'grids', banner: 'heroes', logo: 'logos' }[slot], {
      value,
    });
    return entries
      .filter((r) => r.url && !r.nsfw && !r.epilepsy && !r.humor)
      .slice(0, 12)
      .map((r) => ({ source, url: r.url }));
  }
  return { matches, choices, sources, sourceNames, repository, normal };
})();
