'use strict';

(function (root) {
  const COST = { ground: 1, road: 0.85, building: 3, rock: 6, water: 9, outside: 200, fence: 12, wall: 25, hazard: 80, blocked: 250 };
  const PAINT = {
    ground: [0, 255, 0], road: [255, 255, 0], building: [255, 0, 0], rock: [0, 0, 255], water: [0, 255, 255],
    fence: [255, 0, 255], wall: [255, 255, 255], hazard: [128, 0, 0], blocked: [0, 128, 0],
  };
  const KINDS = Object.keys(PAINT);
  const SUB = 4;
  const WADE = 16;
  const DX = [1, -1, 0, 0, 1, 1, -1, -1], DY = [0, 0, 1, -1, 1, -1, 1, -1];
  const STEP = [1, 1, 1, 1, Math.SQRT2, Math.SQRT2, Math.SQRT2, Math.SQRT2];

  function kindOf(id) {
    const s = id.toLowerCase();
    if (/^(unacc?essible|inaccessible)/.test(s)) return 'blocked';
    if (/^(mines?|minefield|sniper|danger)/.test(s)) return 'hazard';
    if (/^(limit|border|map_border|tree|powerline|ladder|stair|drone|fountain|misc)/.test(s)) return 'skip';
    if (/^(water|river|lake)/.test(s)) return 'water';
    if (/^fence/.test(s)) return 'fence';
    if (/^(wall|obstacle)/.test(s)) return 'wall';
    if (/rock|mountain/.test(s) && !/over_rock/.test(s)) return 'rock';
    if (/road|highway|path|rail|train_track|ramp|pier|dock/.test(s)) return 'road';
    if (/building|structure|roof|cilinder|^terminal|^garages/.test(s)) return 'building';
    if (/ground|terrain|land|dirt|green|tarmac|cement|concrete|gravel|pav|garage|outdoor|floor|forest|ledge/.test(s)) return 'ground';
    return null;
  }

  function uniformGrid(width, height) {
    const cell = Math.min(4, Math.max(1, Math.max(width, height) / 400));
    const cols = Math.max(1, Math.ceil(width / cell)), rows = Math.max(1, Math.ceil(height / cell));
    return { cell, cols, rows, cost: new Float32Array(cols * rows).fill(1), walkable: false };
  }

  async function mapGrid(svgText, baseLayer, width, height, hazards) {
    const grid = uniformGrid(width, height);
    const w = grid.cols * SUB, h = grid.rows * SUB, scale = SUB / grid.cell;
    const host = document.createElement('div');
    host.style.cssText = 'position:absolute;width:0;height:0;overflow:hidden;visibility:hidden';
    host.innerHTML = svgText;
    const svg = host.querySelector('svg');
    if (!svg) return grid;
    document.body.append(host);
    let url;
    try {
      for (const g of [...svg.children]) if (g.nodeName === 'g' && g.id && g.id !== baseLayer) g.remove();
      const jobs = [];
      for (const el of svg.querySelectorAll('path,rect,polygon,polyline,line,circle,ellipse,use')) {
        if (el.closest('defs,clipPath,mask,pattern,symbol')) continue;
        let kind = null;
        for (let p = el; p && p !== svg && !kind; p = p.parentElement) if (p.id) kind = kindOf(p.id);
        const css = getComputedStyle(el);
        jobs.push([el, kind, css.fill !== 'none', css.stroke !== 'none', css.display === 'none']);
      }
      for (const [el, kind, fill, stroke, hidden] of jobs) {
        if (hidden || !kind || kind === 'skip') {
          el.remove();
          continue;
        }
        const color = `rgb(${PAINT[kind].join(',')})`;
        el.style.setProperty('fill', fill ? color : 'none', 'important');
        el.style.setProperty('stroke', stroke ? color : 'none', 'important');
      }
      const style = document.createElementNS('http://www.w3.org/2000/svg', 'style');
      style.textContent = '*{opacity:1!important;fill-opacity:1!important;stroke-opacity:1!important;filter:none!important;mix-blend-mode:normal!important;shape-rendering:crispEdges}';
      svg.append(style);
      svg.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
      svg.removeAttribute('style');
      svg.setAttribute('width', width * scale);
      svg.setAttribute('height', height * scale);
      url = URL.createObjectURL(new Blob([new XMLSerializer().serializeToString(svg)], { type: 'image/svg+xml' }));
      const img = new Image();
      await new Promise((resolve, reject) => {
        img.onload = resolve;
        img.onerror = () => reject(new Error('svg'));
        img.src = url;
      });
      const canvas = document.createElement('canvas');
      canvas.width = w;
      canvas.height = h;
      const ctx = canvas.getContext('2d', { willReadFrequently: true });
      ctx.drawImage(img, 0, 0, width * scale, height * scale);
      ctx.fillStyle = `rgb(${PAINT.hazard.join(',')})`;
      for (const ring of hazards) {
        ctx.beginPath();
        ring.forEach(([x, y], i) => (i ? ctx.lineTo(x * scale, y * scale) : ctx.moveTo(x * scale, y * scale)));
        ctx.closePath();
        ctx.fill();
      }
      readCosts(ctx.getImageData(0, 0, w, h).data, w, grid);
      grid.walkable = true;
      return grid;
    } finally {
      host.remove();
      if (url) URL.revokeObjectURL(url);
    }
  }

  function readCosts(px, w, grid) {
    const shore = new Float32Array(grid.cols * grid.rows);
    for (let r = 0; r < grid.rows; r++) {
      for (let c = 0; c < grid.cols; c++) {
        let sum = 0, fence = 0, wall = 0, hazard = 0, blocked = 0, water = 0;
        for (let y = 0; y < SUB; y++) {
          for (let x = 0; x < SUB; x++) {
            const i = ((r * SUB + y) * w + c * SUB + x) * 4;
            let kind = 'outside';
            if (px[i + 3] > 127) {
              let best = Infinity;
              for (const k of KINDS) {
                const p = PAINT[k], d = Math.abs(px[i] - p[0]) + Math.abs(px[i + 1] - p[1]) + Math.abs(px[i + 2] - p[2]);
                if (d < best) {
                  best = d;
                  kind = k;
                }
              }
            }
            if (kind === 'fence') fence++;
            else if (kind === 'wall') wall++;
            else if (kind === 'hazard') hazard++;
            else if (kind === 'blocked') blocked++;
            else if (kind === 'water') water++;
            sum += COST[kind];
          }
        }
        let cost = sum / (SUB * SUB);
        if (fence > 1) cost = Math.max(cost, COST.fence);
        if (wall > 1) cost = Math.max(cost, COST.wall);
        if (hazard > 1) cost = COST.hazard;
        if (blocked > SUB * SUB / 2) cost = COST.blocked;
        grid.cost[r * grid.cols + c] = cost;
        if (water === SUB * SUB) shore[r * grid.cols + c] = Infinity;
      }
    }
    closeDeepWater(shore, grid);
  }

  function closeDeepWater(shore, grid) {
    const water = shore.map((d) => (d ? 1 : 0));
    spread(shore, grid);
    const deep = shore.map((d) => (d > WADE ? 0 : Infinity));
    spread(deep, grid);
    for (let i = 0; i < deep.length; i++) if (water[i] && deep[i] <= WADE * 4) grid.cost[i] = COST.blocked;
  }

  function spread(dist, { cols, rows, cell }) {
    const relax = (c, r, dx, dy, step) => {
      const x = c + dx, y = r + dy;
      if (x < 0 || y < 0 || x >= cols || y >= rows) return;
      const i = r * cols + c;
      dist[i] = Math.min(dist[i], dist[y * cols + x] + step * cell);
    };
    for (let r = 0; r < rows; r++) {
      for (let c = 0; c < cols; c++) {
        relax(c, r, -1, 0, 1);
        relax(c, r, 0, -1, 1);
        relax(c, r, -1, -1, Math.SQRT2);
        relax(c, r, 1, -1, Math.SQRT2);
      }
      for (let c = cols - 1; c >= 0; c--) relax(c, r, 1, 0, 1);
    }
    for (let r = rows - 1; r >= 0; r--) {
      for (let c = cols - 1; c >= 0; c--) {
        relax(c, r, 1, 0, 1);
        relax(c, r, 0, 1, 1);
        relax(c, r, 1, 1, Math.SQRT2);
        relax(c, r, -1, 1, Math.SQRT2);
      }
      for (let c = 0; c < cols; c++) relax(c, r, -1, 0, 1);
    }
  }

  function cellAt(grid, x, y) {
    const c = Math.min(grid.cols - 1, Math.max(0, Math.floor(x / grid.cell)));
    const r = Math.min(grid.rows - 1, Math.max(0, Math.floor(y / grid.cell)));
    return r * grid.cols + c;
  }

  function field(grid, source, targets) {
    const { cols, rows, cost, cell } = grid, n = cols * rows;
    const dist = new Float32Array(n).fill(Infinity), from = new Int8Array(n).fill(-1), done = new Uint8Array(n);
    let heapCost = new Float32Array(4096), heapNode = new Int32Array(4096), size = 0;
    const push = (d, node) => {
      if (size === heapCost.length) {
        const a = new Float32Array(size * 2), b = new Int32Array(size * 2);
        a.set(heapCost);
        b.set(heapNode);
        heapCost = a;
        heapNode = b;
      }
      let i = size++;
      while (i > 0) {
        const p = (i - 1) >> 1;
        if (heapCost[p] <= d) break;
        heapCost[i] = heapCost[p];
        heapNode[i] = heapNode[p];
        i = p;
      }
      heapCost[i] = d;
      heapNode[i] = node;
    };
    const pop = () => {
      const top = heapNode[0], d = heapCost[--size], node = heapNode[size];
      let i = 0;
      for (;;) {
        let k = i * 2 + 1;
        if (k >= size) break;
        if (k + 1 < size && heapCost[k + 1] < heapCost[k]) k++;
        if (heapCost[k] >= d) break;
        heapCost[i] = heapCost[k];
        heapNode[i] = heapNode[k];
        i = k;
      }
      heapCost[i] = d;
      heapNode[i] = node;
      return top;
    };
    const open = new Set(targets);
    dist[source] = 0;
    push(0, source);
    while (size && open.size) {
      const a = pop();
      if (done[a]) continue;
      done[a] = 1;
      open.delete(a);
      const x = a % cols, y = (a - x) / cols;
      for (let k = 0; k < 8; k++) {
        const nx = x + DX[k], ny = y + DY[k];
        if (nx < 0 || ny < 0 || nx >= cols || ny >= rows) continue;
        const b = ny * cols + nx;
        if (done[b]) continue;
        const d = dist[a] + ((cost[a] + cost[b]) / 2) * STEP[k] * cell;
        if (d < dist[b]) {
          dist[b] = d;
          from[b] = k;
          push(d, b);
        }
      }
    }
    return { dist, from };
  }

  function lineCost(grid, a, b) {
    const { cols, cost, cell } = grid;
    const ax = a % cols, ay = Math.floor(a / cols), bx = b % cols, by = Math.floor(b / cols);
    const len = Math.hypot(bx - ax, by - ay), steps = Math.max(1, Math.ceil(len * 2));
    let sum = 0;
    for (let i = 0; i < steps; i++) {
      const f = (i + 0.5) / steps;
      sum += cost[Math.round(ay + (by - ay) * f) * cols + Math.round(ax + (bx - ax) * f)];
    }
    return (sum / steps) * len * cell;
  }

  function path(grid, fieldFrom, target) {
    const { cols } = grid, cells = [target];
    for (let a = target; fieldFrom.from[a] >= 0;) {
      const k = fieldFrom.from[a];
      a -= DY[k] * cols + DX[k];
      cells.push(a);
    }
    cells.reverse();
    let out = [cells[0]];
    for (let i = 0; i < cells.length - 1;) {
      let j = i + 1;
      for (let k = Math.min(cells.length - 1, i + 120); k > i + 1; k--) {
        const walked = fieldFrom.dist[cells[k]] - fieldFrom.dist[cells[i]];
        if (lineCost(grid, cells[i], cells[k]) <= walked * 1.01 + 0.5) {
          j = k;
          break;
        }
      }
      out.push(cells[j]);
      i = j;
    }
    for (let before = Infinity; out.length < before;) {
      before = out.length;
      const next = [out[0]];
      for (let i = 0; i < out.length - 1;) {
        let j = i + 1, walked = lineCost(grid, out[i], out[j]);
        for (let k = i + 2; k < out.length; k++) {
          walked += lineCost(grid, out[k - 1], out[k]);
          if (lineCost(grid, out[i], out[k]) <= walked * 1.01 + 0.5) j = k;
        }
        next.push(out[j]);
        i = j;
      }
      out = next;
    }
    return out.map((a) => [((a % cols) + 0.5) * grid.cell, (Math.floor(a / cols) + 0.5) * grid.cell]);
  }

  function danger(grid, line) {
    let metres = 0;
    for (let i = 1; i < line.length; i++) {
      const [ax, ay] = line[i - 1], [bx, by] = line[i], len = Math.hypot(bx - ax, by - ay), steps = Math.ceil(len);
      for (let s = 0; s < steps; s++) {
        const f = (s + 0.5) / steps;
        if (grid.cost[cellAt(grid, ax + (bx - ax) * f, ay + (by - ay) * f)] === COST.hazard) metres += len / steps;
      }
    }
    return metres;
  }

  function order(start, between) {
    const n = start.length;
    if (n < 2) return n ? [0] : [];
    return n <= 12 ? exactOrder(start, between, n) : goodOrder(start, between, n);
  }

  function exactOrder(start, between, n) {
    const full = 1 << n, best = new Float64Array(full * n).fill(Infinity), prev = new Int8Array(full * n).fill(-1);
    for (let i = 0; i < n; i++) best[(1 << i) * n + i] = start[i];
    for (let set = 1; set < full; set++) {
      for (let i = 0; i < n; i++) {
        const here = best[set * n + i];
        if (here === Infinity) continue;
        for (let j = 0; j < n; j++) {
          if (set & (1 << j)) continue;
          const at = (set | (1 << j)) * n + j, d = here + between[i][j];
          if (d < best[at]) {
            best[at] = d;
            prev[at] = i;
          }
        }
      }
    }
    let set = full - 1, end = 0;
    for (let i = 1; i < n; i++) if (best[set * n + i] < best[set * n + end]) end = i;
    const out = [];
    while (end >= 0) {
      out.push(end);
      const p = prev[set * n + end];
      set &= ~(1 << end);
      end = p;
    }
    return out.reverse();
  }

  function total(start, between, seq) {
    let sum = start[seq[0]];
    for (let i = 1; i < seq.length; i++) sum += between[seq[i - 1]][seq[i]];
    return sum;
  }

  function goodOrder(start, between, n) {
    let winner = null, winnerCost = Infinity;
    const firsts = [...Array(n).keys()].sort((a, b) => start[a] - start[b]).slice(0, 8);
    for (const first of firsts) {
      let seq = [first];
      const left = new Set([...Array(n).keys()].filter((i) => i !== first));
      while (left.size) {
        const last = seq[seq.length - 1];
        const next = [...left].reduce((a, b) => (between[last][b] < between[last][a] ? b : a));
        left.delete(next);
        seq.push(next);
      }
      let cost = total(start, between, seq);
      for (let better = true; better;) {
        better = false;
        for (let i = 0; i < n; i++) {
          for (let j = i + 1; j < n; j++) {
            const flipped = [...seq.slice(0, i), ...seq.slice(i, j + 1).reverse(), ...seq.slice(j + 1)];
            const c = total(start, between, flipped);
            if (c < cost - 1e-6) {
              seq = flipped;
              cost = c;
              better = true;
            }
          }
        }
        for (let size = 1; size <= 3; size++) {
          for (let i = 0; i + size <= n; i++) {
            const block = seq.slice(i, i + size), rest = [...seq.slice(0, i), ...seq.slice(i + size)];
            for (let j = 0; j <= rest.length; j++) {
              const moved = [...rest.slice(0, j), ...block, ...rest.slice(j)];
              const c = total(start, between, moved);
              if (c < cost - 1e-6) {
                seq = moved;
                cost = c;
                better = true;
                break;
              }
            }
          }
        }
      }
      if (cost < winnerCost) {
        winner = seq;
        winnerCost = cost;
      }
    }
    return winner;
  }

  const api = { COST, kindOf, uniformGrid, mapGrid, cellAt, field, path, danger, order, total };
  if (typeof module !== 'undefined') module.exports = api;
  else root.ShturmanRoute = api;
})(this);
