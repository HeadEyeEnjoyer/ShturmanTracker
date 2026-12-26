'use strict';

(function (root) {
  const W = 1920, H = 1080;
  const FOG = { day: [132, 143, 138], dusk: [138, 116, 100], night: [74, 90, 104] };
  const OUTSIDE = ['forest', 'woods', 'customs', 'interchange', 'shoreline', 'reserve', 'lighthouse', 'streets', 'ground-zero', 'terminal'];
  const INSIDE = ['factory', 'lab', 'lab-dark', 'labyrinth'];
  const THEME_OF = {
    'streets-of-tarkov': 'streets', 'ground-zero-21': 'ground-zero', 'ground-zero-tutorial': 'ground-zero',
    'night-factory': 'factory', 'the-lab': 'lab', 'the-lab-dark': 'lab-dark', 'the-labyrinth': 'labyrinth',
  };

  function random(seed) {
    let s = seed;
    return () => {
      s = (s + 0x6d2b79f5) | 0;
      let x = Math.imul(s ^ (s >>> 15), 1 | s);
      x = (x + Math.imul(x ^ (x >>> 7), 61 | x)) ^ x;
      return ((x ^ (x >>> 14)) >>> 0) / 4294967296;
    };
  }

  function layer(paint, w = W, h = H) {
    const c = document.createElement('canvas');
    c.width = w;
    c.height = h;
    paint(c.getContext('2d'), w, h);
    return c;
  }

  function disc(g, color, x, y, r, from = 0, to = 7) {
    g.fillStyle = color;
    g.beginPath();
    g.arc(x, y, r, from, to);
    g.fill();
  }

  const fogs = new Map();
  function fog(seed, time) {
    const key = `${seed}|${time}`;
    if (fogs.has(key)) return fogs.get(key);
    const c = layer((g, w, h) => {
      const r = random(seed), grid = 64, v = [...Array(grid * grid)].map(r), img = g.createImageData(w, h), color = FOG[time];
      const at = (x, y) => v[(((y % grid) + grid) % grid) * grid + (((x % grid) + grid) % grid)], ease = (t) => t * t * (3 - 2 * t);
      const value = (x, y) => {
        const ix = Math.floor(x), iy = Math.floor(y), fx = ease(x - ix), fy = ease(y - iy);
        return (at(ix, iy) * (1 - fx) + at(ix + 1, iy) * fx) * (1 - fy) + (at(ix, iy + 1) * (1 - fx) + at(ix + 1, iy + 1) * fx) * fy;
      };
      for (let y = 0; y < h; y++) {
        const band = Math.sin((y / h) * Math.PI) ** 1.5;
        for (let x = 0; x < w; x++) {
          let n = 0;
          for (let o = 0, a = 0.5, f = 1; o < 4; o++, a /= 2, f *= 2) n += a * value((x / w) * 8 * f, (y / h) * 4 * f);
          img.data.set([...color, Math.max(0, n - 0.24) * 330 * band], (y * w + x) * 4);
        }
      }
      g.putImageData(img, 0, 0);
    }, 384, 160);
    fogs.set(key, c);
    return c;
  }

  let grainUrl = null;
  const grain = () => (grainUrl ??= layer((g, w, h) => {
    const r = random(31), img = g.createImageData(w, h);
    for (let i = 0; i < img.data.length; i += 4) {
      const v = 60 + r() * 150;
      img.data.set([v, v, v, 255], i);
    }
    g.putImageData(img, 0, 0);
  }, 240, 240).toDataURL());

  function fall(g, weather, w, h, r = random(77)) {
    if (weather === 'rain') {
      g.strokeStyle = 'rgba(168,182,188,0.16)';
      g.lineWidth = 1.2;
      g.beginPath();
      for (let i = 0; i < 420; i++) {
        const x = r() * w * 1.1, y = r() * h, l = 16 + r() * 34;
        g.moveTo(x, y);
        g.lineTo(x - l * 0.16, y + l);
      }
      g.stroke();
    }
    if (weather === 'snow') for (let i = 0; i < 520; i++) disc(g, `rgba(206,214,216,${0.12 + r() * 0.4})`, r() * w, r() * h, 0.7 + r() ** 3 * 2.8);
  }

  function normalize({ map, time, weather } = {}) {
    const known = THEME_OF[map] || map, name = known === 'icebreaker' || OUTSIDE.includes(known) || INSIDE.includes(known) ? known : 'forest';
    const t = map === 'night-factory' ? 'night' : FOG[time] ? time : 'day';
    const w = INSIDE.includes(name) ? 'inside' : name === 'icebreaker' ? 'snow' : ['rain', 'snow'].includes(weather) ? weather : 'clear';
    return { name, time: t, weather: w, key: `${name}|${t}|${w}` };
  }

  function picture(options) {
    const { name, time, weather } = normalize(options);
    if (name === 'labyrinth') return 'scenes/labyrinth-day.webp';
    if (name === 'lab' || name === 'lab-dark') return `scenes/lab-${name === 'lab' ? 'day' : 'night'}.webp`;
    return `scenes/${name}-${time}${weather === 'snow' && name !== 'icebreaker' ? '-snow' : ''}.webp`;
  }

  const loaded = new Map();

  function load(options) {
    const url = picture(options);
    let image = loaded.get(url);
    if (!image) {
      image = new Image();
      image.src = url;
      image.ready = image.decode();
      image.ready.catch(() => loaded.delete(url));
    }
    loaded.delete(url);
    loaded.set(url, image);
    if (loaded.size > 2) loaded.delete(loaded.keys().next().value);
    return image;
  }

  function build(options) {
    const { time, weather, key } = normalize(options);
    return {
      key, weather, time, image: load(options), fogFar: fog(5, time), fogNear: fog(9, time), grain: grain(),
      fogAlpha: weather === 'inside' ? 0.18 : weather === 'rain' ? 0.6 : weather === 'snow' ? 0.5 : 0.42,
    };
  }

  function flat(options) {
    const { weather } = normalize(options), image = load(options);
    return image.ready.then(() => layer((g) => {
      g.drawImage(image, 0, 0, W, H);
      fall(g, weather, W, H);
    }));
  }

  root.ShturmanScenes = { build, flat, normalize, picture };
})(this);
