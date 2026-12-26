// 이모지 대신 나오는 도트 그림 글꼴(Views/Web/icons.ttf)을 만듭니다.
// 웹 화면은 이모지를 글자로 쓰므로, 웹판을 고치지 않고 그 글자의 모양만 도트 그림으로 바꿔 끼웁니다. (Views/Web/pc.js)
// 그림은 가로세로 9점입니다. 이미 있는 아이콘은 Assets/UI의 PNG를 쓰고, 나머지는 아래에 직접 찍은 도트입니다.
// 쓰는 법: node Tools/make-icons.mjs [웹판 폴더]   (폴더를 주면 그림이 없는 이모지를 알려 줍니다. update-web.ps1이 이렇게 부릅니다)
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";

const ROOT = new URL("../", import.meta.url);

const COLORS = {
    k: "#2b2b36", w: "#ffffff", e: "#fff8d0", g: "#cfd8dc", G: "#78909c", D: "#455a64",
    r: "#e53935", R: "#a31f1f", o: "#fb8c00", O: "#d35400", y: "#ffd54f", Y: "#f9a825", B: "#b8860b",
    n: "#7cc242", N: "#2e7d32", b: "#42a5f5", d: "#1e5fb4", c: "#b2ebf2", C: "#26a6c4",
    p: "#f48fb1", v: "#b27edb", V: "#6a3a9a", s: "#ffcc99", S: "#d98e52", t: "#6d4c41", T: "#c88a4a",
};

// 이미 있는 아이콘
const FILES = {
    "🎮": "icon_play", "💎": "icon_mega", "🎒": "icon_bag", "❤": "icon_heart", "🍎": "icon_feed",
    "📊": "icon_growth", "⚡": "fx_paralysis", "❄": "fx_freeze", "☠": "fx_poison", "💀": "fx_badpoison", "💩": "fx_poop",
};

// 직접 찍은 것. 글자가 여럿이면 같은 그림을 씁니다.
const DOTS = {
    "🔥": `
....R....
...RrR...
...RrrR..
.R.RrorR.
RrRrroorR
RrrroyorR
RrroyyorR
.RroyyoR.
..RRRRR..`,
    "✨": `
......Y..
...Y.YyY.
...Y..Y..
..YyY....
YYyeyYY..
..YyY....
...Y..Y..
...Y.YyY.
......Y..`,
    "⭐🌟": `
....Y....
....Y....
...YyY...
YYYyyyYYY
.YyyyyyY.
..YyyyY..
..YyyyY..
.YyY.YyY.
.YY...YY.`,
    "🎁": `
..Yy.yY..
..Y.y.Y..
rrrryrrrr
rrrryrrrr
RRRRYRRRR
.rrryrrr.
.rrryrrr.
.rrryrrr.
.RRRYRRR.`,
    "🏅": `
bb.....dd
bbb...ddd
.bbb.ddd.
..bbddd..
...BBB...
..BeyyB..
.ByyyyYB.
..ByyYB..
...BBB...`,
    "🏆": `
.YyyyyyY.
YYeyyyYYY
Y.eyyyY.Y
YYeyyyYYY
..YyyyY..
...YyY...
....Y....
...BYB...
..BBBBB..`,
    "👑": `
.........
r...r...r
Y..YyY..Y
yY.YyY.Yy
yyYyyyYyy
yyyyyyyyY
yryybyyrY
YYYYYYYYY
BBBBBBBBB`,
    "🎯": `
..rrrrr..
.rrwwwrr.
rrwwwwwrr
rwwrrrwwr
rwwrrrwwr
rwwrrrwwr
rrwwwwwrr
.rrwwwrr.
..rrrrr..`,
    "🛡": `
kkkkkkkkk
kbbbbdddk
kbwbbdddk
kbwbbdddk
kbbbbdddk
.kbbbddk.
.kbbbddk.
..kbbdk..
...kkk...`,
    "🔗": `
.....bbb.
....b...b
...bb...b
...b.C.bb
..CC.b.C.
.C...bCC.
CC...CC..
.C..CC...
..CCC....`,
    "♾": `
.........
.........
.bbb.ddd.
bb.bbd.dd
b...b...d
bb.dbb.dd
.ddd.bbb.
.........
.........`,
    "⚔": `
Gg.....gG
gwG...Gwg
.GwG.GwG.
..GwGwG..
...GwG...
.Y.w.w.Y.
..YY.YY..
.tY...Yt.
t.......t`,
    "💥": `
r...r...r
.r.rrr.r.
..rooor..
.rooyoor.
rroyyyorr
.rooyoor.
..rooor..
.r.rrr.r.
r...r...r`,
    "💡": `
..YYYYY..
.YyeyyyY.
YyeyyyyyY
YyyyyyyyY
YyyyyyyyY
.YyyyyyY.
..YyyyY..
...GGG...
...DDD...`,
    "⚠": `
....O....
...OyO...
...OyO...
..OykyO..
..OykyO..
.OyykyyO.
.OyyyyyO.
OyyykyyyO
OOOOOOOOO`,
    "🧲": `
ggg...ggg
ggG...ggG
rrr...rrR
rrr...rrR
rrr...rrR
rrrr.rrrR
rrrrrrrrR
.rrrrrrR.
..RRRRR..`,
    "⏱": `
...GGG...
....G..G.
..GGGGG..
.GwwwwwG.
GwwwrwwwG
GwwwrwwwG
GwwwwrwwG
.GwwwwwG.
..GGGGG..`,
    "🧬": `
.bb...rr.
.bGGGGGr.
..bb.rr..
...brr...
..rr.bb..
.rGGGGGb.
.rr...bb.
..rr.bb..
...rbb...`,
    "⬆": `
....n....
...nnn...
..nnnnn..
.nnnnnnN.
nnnnnnnNN
...nnN...
...nnN...
...nnN...
...NNN...`,
    "⬇": `
...bbd...
...bbd...
...bbd...
...bbd...
bbbbbbbdd
.bbbbbbd.
..bbbbd..
...bbd...
....d....`,
    "🔮": `
..vvvvv..
.vwvvvvv.
vwvvvvvvV
vvvvvvvvV
vvvvvvvVV
.vvvvvVV.
..VVVVV..
..TTTTT..
.ttttttt.`,
    "📋": `
...GGG...
.ttGGGtt.
.twwwwwt.
.twGGGwt.
.twwwwwt.
.twGGGwt.
.twwwwwt.
.twGGwwt.
.ttttttt.`,
    "💤": `
.....bbbb
......bb.
.....bb..
.....bbbb
ddddd....
...dd....
..dd.....
ddddd....
.........`,
    "🎉": `
...r..b.Y
.Y...r...
....Y..n.
..O....r.
.Oyy.b...
.OyyO..Y.
OyyOO.r..
OyOO.....
OO.......`,
    "📘": `
.bbbbbbb.
bdbbbbbbb
bdbwwwwbb
bdbwwwwbb
bdbbbbbbb
bdbbbbbbb
bdbbbbbbb
bggggggg.
.ddddddd.`,
    "📖": `
.........
.www.www.
RwwwGwwwR
RwggGggwR
RwwwGwwwR
RwggGggwR
RwwwGwwwR
RRRwGwRRR
...RRR...`,
    "🤖": `
....r....
....G....
.ggggggg.
.gCCgCCg.
GgCkgCkgG
.ggggggg.
.gkwkwkg.
.GGGGGGG.
.........`,
    "🤝": `
.........
.........
bb.....rr
bbss.ssrr
bbsssssrr
bbssSssrr
..sSsSs..
...s.s...
.........`,
    "⏸": `
.........
.DD...DD.
.DD...DD.
.DD...DD.
.DD...DD.
.DD...DD.
.DD...DD.
.DD...DD.
.........`,
    "🔄": `
..bbbb.b.
.bb..bbb.
bb..bbbb.
b........
.........
........d
.dddd..dd
.ddd..dd.
.d.dddd..`,
    "💪": `
...sss...
..ssss...
..sSs....
..ss.....
..ss.sss.
..sssssss
.ssssssSs
.sssssSS.
..SSSSS..`,
    "👟": `
.........
.rr......
.rrr.....
.rrwr....
.rrrwrr..
rrrrrrrrr
rrrrrrrrr
wwwwwwwww
GGGGGGGGG`,
    "🌊": `
.........
...bbb...
..bbcbb..
.bbc..cb.
.bbc.....
bbbbc...c
bbbbbccbb
bbbbbbbbb
ddddddddd`,
    "🌀": `
..bbbbb..
.bb...bb.
bb..b..bb
b..bbb..b
b.bb.b..b
b.b...bbb
b.bb.....
bb.bbbbb.
.bb......`,
    "👀": `
.........
.kkk.kkk.
kwwwkwwwk
kwwwkwwwk
kwkkkwkkk
kwkkkwkkk
kwwwkwwwk
.kkk.kkk.
.........`,
    "👏": `
o..o..o..
.o.o.o...
....s.s..
..s.s.s.s
..sssssss
.sssssssS
.ssssssS.
..ssssSS.
...SSS...`,
    "😢": `
..yyyyy..
.yyyyyyy.
yykyyykyy
yykyyykyy
yyyyyyyby
yyykkkybb
yykyyykbb
.yyyyyyb.
..YYYYY..`,
    "😭": `
..yyyyy..
.yyyyyyy.
ykkyyykky
yybyyybyy
yybkkkbyy
yybkrkbyy
yybkkkbyy
.ybyyyby.
..YYYYY..`,
    "🥹": `
..yyyyy..
.yyyyyyy.
ykkyyykky
ykwyyykwy
ybbyyybby
yyyyyyyyy
yyykkkyyy
.ykyyyky.
..YYYYY..`,
    "💍": `
...ccC...
..cwcCC..
...cCC...
..YYYYY..
.Yy...YY.
.y.....Y.
.y.....Y.
.YY...YY.
..YYYYY..`,
    "📂": `
.........
.YYY.....
YyyyYYYY.
YyyyyyyY.
YYYYYYYYY
YyyyyyyyY
YyyyyyyY.
YYYYYYYY.
.........`,
    "🍃": `
......nnn
....nnnnN
...nnnnNN
..nnnnNnN
..nnnNnnN
..nnNnnN.
..nNnnN..
..NNNN...
.N.......`,
    "🌿": `
....n....
...nnn.nn
.n.nNnnn.
nnn.N.n..
.nnnNnnn.
..n.Nnnn.
.nn.N.n..
..nnN....
....N....`,
    "⚙": `
....G....
.G.GGG.G.
..GGGGG..
.GG...GG.
GGG...GGG
.GG...GG.
..GGGGG..
.G.GGG.G.
....G....`,
    "💢": `
..r...r..
..r...r..
rr.....rr
.........
.........
.........
rr.....rr
..r...r..
..r...r..`,
    "🍙": `
...GGG...
..GwwwG..
..GwwwG..
.GwwwwwG.
.GwwwwwG.
GwwkkkwwG
GwwkkkwwG
GwwkkkwwG
.GGkkkGG.`,
    "🍚": `
...ggg...
..gwwwg..
.gwwgwwg.
.gwgwwwg.
ddddddddd
.bbwbwbb.
.bbbbbbb.
..bbbbb..
...ddd...`,
    "🏁": `
tkwkwkwkw
twkwkwkwk
tkwkwkwkw
twkwkwkwk
tkwkwkwkw
t........
t........
t........
t........`,
    "🌪": `
GGGGGGGGG
.ggggggg.
GGGGGGGG.
..gggggg.
..GGGGG..
...ggg...
...GG....
....g....
....G....`,
    "🎲": `
.rrrrrrr.
rrrrrrrrR
rrwrrrwrR
rrrrrrrrR
rrrrwrrrR
rrrrrrrrR
rrwrrrwrR
rrrrrrrrR
.RRRRRRR.`,
    "👆": `
...tt....
..tsst...
..tsst...
..tsstt..
.ttsstst.
tstssssst
tsssssst.
.tssssst.
..ttttt..`,
    "📏": `
.........
.........
YYYYYYYYY
YkykykykY
YyykyyykY
YyyyyyyyY
YYYYYYYYY
.........
.........`,
    "🌐": `
..ddddd..
.dbwbwbd.
dbwbwbwbd
dwwwwwwwd
dbwbwbwbd
dwwwwwwwd
dbwbwbwbd
.dbwbwbd.
..ddddd..`,
    "⏭": `
.........
b...b...d
bb..bb..d
bbb.bbb.d
bbbbbbbbd
bbb.bbb.d
bb..bb..d
b...b...d
.........`,
    "🚫": `
..rrrrr..
.rr...rr.
rrrr...rr
r..rr...r
r...r...r
r...rr..r
rr...rrrr
.rr...rr.
..rrrrr..`,
    "🐾": `
..tt.tt..
..tt.tt..
tt.....tt
tt.ttt.tt
..ttttt..
.ttttttt.
.ttttttt.
..tt.tt..
.........`,
    "🏠": `
....r....
...rrr.t.
..rrrrrt.
.rrrrrrr.
rrrrrrrrr
.TeeeeeT.
.TebbttT.
.TebbttT.
.TTTTttT.`,
    "🥇": `
..BBBBB..
.ByyyyyB.
ByyykyyyB
ByykkyyyB
ByyykyyyB
ByyykyyyB
ByykkkyyB
.ByyyyyB.
..BBBBB..`,
    "🥈": `
..GGGGG..
.GgggggG.
GggkkkggG
GggggkggG
GggkkkggG
GggkggggG
GggkkkggG
.GgggggG.
..GGGGG..`,
    "🥉": `
..ttttt..
.tTTTTTt.
tTTkkkTTt
tTTTTkTTt
tTTTkkTTt
tTTTTkTTt
tTTkkkTTt
.tTTTTTt.
..ttttt..`,
    "☁": `
.........
...bbb...
..bwwwbb.
.bwwwwwwb
bwwwwwwwb
bwwwwwwwb
bcccccccb
.bbbbbbb.
.........`,
    "🚪": `
.ttttttt.
.tTTTTTt.
.tTTTTTt.
.tTTTTTt.
.tTTTTyt.
.tTTTTTt.
.tTTTTTt.
.tTTTTTt.
ttttttttt`,
};

// ===== 그림 읽기: 한 줄에 색 9개, 빈 점은 null =====
const SIZE = 9;

function fromText(name, text) {
    const rows = text.trim().split("\n").map(row => [...row].map(dot => dot === "." ? null : COLORS[dot] ?? fail(`${name}: 모르는 색 ${dot}`)));
    if (rows.length !== SIZE || rows.some(row => row.length !== SIZE)) fail(`${name}: 가로세로가 ${SIZE}점이 아닙니다.`);
    return rows;
}

function fail(message) { throw new Error(message); }

// 우리 아이콘 PNG (8비트 RGBA 또는 팔레트)
function fromPng(name) {
    const file = fs.readFileSync(new URL(`Assets/UI/${name}.png`, ROOT)), parts = {};
    for (let at = 8; at < file.length;) {
        const length = file.readUInt32BE(at), type = file.toString("latin1", at + 4, at + 8);
        parts[type] = Buffer.concat([parts[type] ?? Buffer.alloc(0), file.subarray(at + 8, at + 8 + length)]);
        at += 12 + length;
    }
    const width = parts.IHDR.readUInt32BE(0), height = parts.IHDR.readUInt32BE(4), depth = parts.IHDR[8], kind = parts.IHDR[9];
    if (width !== SIZE || height !== SIZE || depth !== 8 || (kind !== 6 && kind !== 3)) fail(`${name}.png: 읽을 수 없는 형식 (${width}x${height}, ${depth}비트, ${kind})`);
    const step = kind === 6 ? 4 : 1, line = width * step, data = zlib.inflateSync(parts.IDAT), rows = [];
    let above = Buffer.alloc(line);
    for (let y = 0; y < height; y++) {
        const start = y * (line + 1) + 1, filter = data[start - 1], row = Buffer.from(data.subarray(start, start + line));
        for (let i = 0; i < line; i++) {
            const a = i < step ? 0 : row[i - step], b = above[i], c = i < step ? 0 : above[i - step], p = a + b - c;
            const near = Math.abs(p - a) <= Math.abs(p - b) && Math.abs(p - a) <= Math.abs(p - c) ? a : Math.abs(p - b) <= Math.abs(p - c) ? b : c;
            row[i] += [0, a, b, (a + b) >> 1, near][filter];
        }
        rows.push(Array.from({ length: width }, (_, x) => {
            const [rgb, alpha] = kind === 6 ? [row.subarray(x * 4, x * 4 + 3), row[x * 4 + 3]] : [parts.PLTE.subarray(row[x] * 3, row[x] * 3 + 3), parts.tRNS?.[row[x]] ?? 255];
            return alpha < 128 ? null : "#" + rgb.toString("hex");
        }));
        above = row;
    }
    return rows;
}

const icons = new Map(); // 글자 번호 → 그림
for (const [letters, picture] of [...Object.entries(FILES).map(([e, file]) => [e, fromPng(file)]), ...Object.entries(DOTS).map(([e, text]) => [e, fromText(e, text)])])
    for (const letter of letters) icons.set(letter.codePointAt(0), picture);
const codes = [...icons.keys()].sort((a, b) => a - b);

// ===== 글꼴: 색마다 한 겹씩 칠하는 글자(COLR)입니다. 글자 크기 14px에서 한 점이 정확히 2px이 됩니다. =====
const DOT = 128, EM = 7 * DOT, ADVANCE = 9.5 * DOT, TOP = 7 * DOT; // 아래 두 점은 글줄 밑으로 내려갑니다.
const ASCENT = Math.round(0.93 * EM), DESCENT = Math.round(0.25 * EM); // 줄 높이가 달라지지 않게 본문 글꼴보다 작게

// 칠할 점들의 테두리를 따라 도형을 만듭니다. (바깥은 시계 방향, 구멍은 반대 방향)
function outline(isOn) {
    const next = new Map(), key = (x, y) => y * (SIZE + 1) + x, contours = [];
    const add = (x0, y0, x1, y1) => next.set(key(x0, y0), [...next.get(key(x0, y0)) ?? [], [x1, y1]]);
    for (let y = 0; y < SIZE; y++) for (let x = 0; x < SIZE; x++) {
        if (!isOn(x, y)) continue;
        if (!isOn(x, y - 1)) add(x, y, x + 1, y);
        if (!isOn(x + 1, y)) add(x + 1, y, x + 1, y + 1);
        if (!isOn(x, y + 1)) add(x + 1, y + 1, x, y + 1);
        if (!isOn(x - 1, y)) add(x, y + 1, x, y);
    }
    for (const [start, ends] of next) while (ends.length) {
        const points = [];
        for (let at = start; ;) {
            const [x, y] = next.get(at).pop();
            points.push([x, y]);
            at = key(x, y);
            if (at === start) break;
        }
        const corners = points.filter(([x, y], i) => { // 곧게 이어지는 점은 뺍니다.
            const [px, py] = points.at(i - 1), [nx, ny] = points[(i + 1) % points.length];
            return (px !== x || nx !== x) && (py !== y || ny !== y);
        });
        contours.push(corners.map(([x, y]) => [x * DOT, TOP - y * DOT]));
    }
    return contours;
}

const u8 = (...n) => Buffer.from(n), u16 = (...n) => Buffer.concat(n.map(v => { const b = Buffer.alloc(2); b.writeUInt16BE(v & 0xffff); return b; }));
const u32 = (...n) => Buffer.concat(n.map(v => { const b = Buffer.alloc(4); b.writeUInt32BE(v >>> 0); return b; }));
const pad = b => Buffer.concat([b, Buffer.alloc(-b.length & 3)]);

let maxPoints = 0, maxContours = 0;
function glyph(contours) {
    if (!contours.length) return Buffer.alloc(0);
    const points = contours.flat(), xs = points.map(p => p[0]), ys = points.map(p => p[1]), flags = [], dx = [], dy = [];
    let ends = -1, x = 0, y = 0;
    for (const [px, py] of points) {
        flags.push(1 | (px === x ? 16 : 0) | (py === y ? 32 : 0));
        if (px !== x) dx.push(u16(px - x));
        if (py !== y) dy.push(u16(py - y));
        [x, y] = [px, py];
    }
    maxPoints = Math.max(maxPoints, points.length);
    maxContours = Math.max(maxContours, contours.length);
    return pad(Buffer.concat([u16(contours.length, Math.min(...xs), Math.min(...ys), Math.max(...xs), Math.max(...ys)),
        ...contours.map(c => u16(ends += c.length)), u16(0), u8(...flags), ...dx, ...dy]));
}

// 0번은 빈 글자, 그다음은 이모지 하나에 하나씩, 그 뒤는 색마다 한 겹씩
const glyphs = [glyph([]), ...codes.map(code => glyph(outline((x, y) => icons.get(code)[y]?.[x])))];
const palette = [], bases = [], layers = [], drawn = new Map();
codes.forEach((code, index) => {
    const picture = icons.get(code);
    if (!drawn.has(picture)) {
        const colors = [...new Set(picture.flat().filter(Boolean))], first = layers.length;
        colors.forEach((color, order) => {
            // 뒤에 칠할 색과 맞닿은 점까지 깔아 두어야, 점이 픽셀에 딱 맞지 않을 때 색 사이에 틈이 보이지 않습니다.
            const isLater = (x, y) => colors.indexOf(picture[y]?.[x] ?? null) > order, isMine = (x, y) => picture[y]?.[x] === color;
            glyphs.push(glyph(outline((x, y) => isMine(x, y) || (isLater(x, y) && (isMine(x - 1, y) || isMine(x + 1, y) || isMine(x, y - 1) || isMine(x, y + 1))))));
            if (!palette.includes(color)) palette.push(color);
            layers.push(u16(glyphs.length - 1, palette.indexOf(color)));
        });
        drawn.set(picture, u16(first, colors.length));
    }
    bases.push(Buffer.concat([u16(index + 1), drawn.get(picture)]));
});

const bmp = codes.filter(code => code < 0x10000), glyphOf = code => codes.indexOf(code) + 1;
const power = n => 2 ** Math.floor(Math.log2(n)), search = (n, size) => [power(n) * size, Math.log2(power(n)), (n - power(n)) * size];

function cmap() {
    const ends = [...bmp, 0xffff], count = ends.length;
    const basic = u16(4, 16 + count * 8, 0, count * 2, ...search(count, 2), ...ends, 0, ...ends, ...bmp.map(code => glyphOf(code) - code), 1, ...ends.map(() => 0));
    const full = Buffer.concat([u16(12, 0), u32(16 + codes.length * 12, 0, codes.length), ...codes.map(code => u32(code, code, glyphOf(code)))]);
    // 이모지 뒤에 붙는 "그림으로"(U+FE0F) 표시도 아는 글꼴이라고 적습니다.
    const emoji = Buffer.concat([u16(14), u32(21 + 4 + codes.length * 4, 1), u8(0, 0xfe, 0x0f), u32(21, 0, codes.length), ...codes.map(code => u8(code >> 16, (code >> 8) & 255, code & 255, 0))]);
    const start = 4 + 3 * 8, tables = [emoji, basic, full].map(pad);
    return Buffer.concat([u16(0, 3), u16(0, 5), u32(start), u16(3, 1), u32(start + tables[0].length), u16(3, 10), u32(start + tables[0].length + tables[1].length), ...tables]);
}

function names() {
    const list = [[1, "TamaPoke Icons"], [2, "Regular"], [3, "TamaPoke Icons"], [4, "TamaPoke Icons"], [5, "Version 1.0"], [6, "TamaPokeIcons"]];
    const texts = list.map(([, text]) => Buffer.from(text, "utf16le").swap16());
    let at = 0;
    return Buffer.concat([u16(0, list.length, 6 + list.length * 12), ...list.map(([id], i) => { const row = u16(3, 1, 0x409, id, texts[i].length, at); at += texts[i].length; return row; }), ...texts]);
}

const offsets = [0];
for (const g of glyphs) offsets.push(offsets.at(-1) + g.length);
const bottom = TOP - SIZE * DOT, right = SIZE * DOT;
const tables = {
    "COLR": Buffer.concat([u16(0, bases.length), u32(14, 14 + bases.length * 6), u16(layers.length), ...bases, ...layers]),
    "CPAL": Buffer.concat([u16(0, palette.length, 1, palette.length), u32(14), u16(0), ...palette.map(color => { const [r, g, b] = Buffer.from(color.slice(1), "hex"); return u8(b, g, r, 255); })]),
    "OS/2": Buffer.concat([u16(4, ADVANCE, 400, 5, 0, EM / 2, EM / 2, 0, 0, EM / 2, EM / 2, 0, 0, 50, EM / 4, 0), Buffer.alloc(10), u32(0, 0, 0, 0), Buffer.from("TAMA"),
        u16(0xc0, bmp[0], 0xffff, ASCENT, -DESCENT, 0, TOP, -bottom), u32(1, 0), u16(EM / 2, EM * 0.7, 0, 32, 1)]),
    "cmap": cmap(),
    "glyf": Buffer.concat(glyphs),
    "head": Buffer.concat([u32(0x10000, 0x10000, 0, 0x5f0f3cf5), u16(0x000b, EM), u32(0, 0, 0, 0), u16(0, bottom, right, TOP, 0, 8, 2, 1, 0)]),
    "hhea": Buffer.concat([u32(0x10000), u16(ASCENT, -DESCENT, 0, ADVANCE, 0, ADVANCE - right, right, 1, 0, 0, 0, 0, 0, 0, 0, glyphs.length)]),
    "hmtx": Buffer.concat(glyphs.map(g => u16(ADVANCE, g.length ? g.readInt16BE(2) : 0))),
    "loca": u32(...offsets),
    "maxp": Buffer.concat([u32(0x10000), u16(glyphs.length, maxPoints, maxContours, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0)]),
    "name": names(),
    "post": u32(0x30000, 0, (-100 << 16) | 50, 0, 0, 0, 0, 0),
};

const sum = b => { let total = 0; for (let i = 0; i < b.length; i += 4) total = (total + b.readUInt32BE(i)) >>> 0; return total; };
const tags = Object.keys(tables).sort((a, b) => a < b ? -1 : 1), directory = [], body = [];
let at = 12 + tags.length * 16;
for (const tag of tags) {
    const data = pad(tables[tag]);
    directory.push(Buffer.from(tag), u32(sum(data), at, tables[tag].length));
    body.push(data);
    at += data.length;
}
const font = Buffer.concat([u32(0x10000), u16(tags.length, ...search(tags.length, 16)), ...directory, ...body]);
font.writeUInt32BE((0xb1b0afba - sum(font)) >>> 0, 12 + tags.length * 16 + body.slice(0, tags.indexOf("head")).reduce((n, b) => n + b.length, 0) + 8);
fs.writeFileSync(new URL("Views/Web/icons.ttf", ROOT), font);
console.log(`Views/Web/icons.ttf: 그림 ${codes.length}개, ${Math.round(font.length / 1024)}KB`);

if (process.argv[2]) {
    const files = fs.readdirSync(process.argv[2], { recursive: true }).filter(file => /\.(razor|cs|js|json)$/.test(file) && !/(^|[\\/])(bin|obj)[\\/]/.test(file));
    const used = new Set();
    for (const file of files) {
        const text = fs.readFileSync(path.join(process.argv[2], file), "utf8").replace(/@\*[^]*?\*@|\/\*[^]*?\*\/|(?<!:)\/\/.*/g, ""); // 주석은 빼고
        for (const [emoji] of text.matchAll(/\p{Emoji_Presentation}|\p{Extended_Pictographic}(?=\uFE0F)/gu)) used.add(emoji);
    }
    const missing = [...used].filter(emoji => !icons.has(emoji.codePointAt(0)));
    console.log(missing.length ? `그림이 없는 이모지: ${missing.join(" ")}  (DOTS에 그림을 더하고 다시 실행하세요)` : `웹판의 이모지 ${used.size}가지가 모두 있습니다.`);
}
