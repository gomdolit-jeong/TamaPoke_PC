// PC판: 웹판의 js/cloud.js 자리에 들어가는 파일입니다. 함수 이름과 돌려주는 값은 웹판과 같습니다.
// 구글이 앱 안의 웹 화면 로그인을 막아서, 로그인과 서버 저장은 PC 프로그램이 대신 합니다. (Utils/Cloud/WebCloud.cs)
const HOST = "https://pc.tamapoke.example/cloud/";

async function call(name, ...args) {
    const response = await fetch(HOST + name, { method: "POST", body: JSON.stringify(args) });
    const { value, error } = await response.json();
    if (error) throw new Error(error);
    if (name === "load" || name === "save") nextLook = performance.now() + LOOK_REST;
    return value ?? null;
}

let page, user = null;

function setUser(uid) {
    user = uid;
    settle(localStorage.getItem(SAVE + uid)); // 켤 때도 시간만 흐른 세이브면 묻지 않습니다.
    return page.invokeMethodAsync("OnAuthChanged", uid);
}

function changeUser(uid) {
    localStorage.removeItem("pc.guest"); // 게스트로 바로 들어가기 표시 (pc.js)
    return setUser(uid);
}

export async function init(dotnet) {
    page = dotnet;
    setUser(await call("init"));
    document.addEventListener("visibilitychange", () => {
        if (document.visibilityState === "hidden") page.invokeMethodAsync("OnPageHidden");
    });

    // PC 프로그램이 부르는 것: 만료된 로그인을 다시 했을 때, 끝내기 전에 서버에 올릴 때
    window.pcSignedIn = changeUser;
    window.pcLeave = async () => {
        await page.invokeMethodAsync("OnPageHidden");
        window.chrome.webview.postMessage("left:");
    };
}

// 성공하면 빈 문자열, 실패하면 오류 코드를 돌려줍니다. (기다리는 사이에 다시 누르면 앞의 것은 아무 일 없이 끝남)
export async function signIn() {
    try {
        const uid = await call("signIn");
        if (uid) await changeUser(uid);
        return "";
    } catch (error) {
        return error.message || "unknown";
    }
}

export async function signOut() {
    await call("signOut");
    await changeUser(null);
}

// ===== 다른 기기에서 저장한 세이브 이어받기 =====
// 다른 기기가 저장했을 때 웹판은 이 기기의 세이브가 마지막으로 서버와 맞춘 세이브와 똑같으면 서버 것을 받고, 다르면 어느 쪽을 쓸지 묻습니다.
// PC판은 켜 두기만 해도 나이가 늘어서 늘 다릅니다. 그래서 시간만 흘렀으면 지금 세이브를 맞춘 세이브로 적어 두어 묻지 않고 받게 합니다.
const SAVE = "tamapoke.save.user.", VERSION = "tamapoke.cloud.version.", SYNCED = "tamapoke.cloud.synced."; // 웹판 SaveStore.cs와 CloudSave.cs가 쓰는 이름

// 시간이 흐르기만 해도 늘거나 주는 값 (웹판 PokemonState의 Tick과 WalkTick)
const GROWS = ["AgeSeconds", "AgeMinutes", "Joy", "Poops", "CareMistakes", "MistakeCooldown", "NeglectTicks", "Streak", "LastPlayedDate"];
const FALLS = ["AgeSeconds", "Fullness", "Joy", "Energy", "Hygiene", "Weight", "Bond", "MistakeCooldown", "NeglectTicks", "Streak",
    "IsSleeping", "IsEvolutionPostponed", "IsFarewellPostponed"];
const FOUND = ["Items", "MegaShards"]; // 산책하다 저절로 줍는 것
const MAX_IDLE_MINUTES = 10; // 인터넷이 끊겨 더 오래 흘렀으면 그동안 자란 것이 아까울 수 있어 묻게 둡니다.

function isIdle(before, now, key, owner) {
    if (before === now || (before === undefined && !now)) return true; // 업데이트로 새로 생긴 값은 기본값이면 그대로인 것
    if (before && now && typeof before === "object" && typeof now === "object")
        return Object.keys({ ...before, ...now }).every((name) => isIdle(before[name], now[name], name, before));
    if (now > before) return GROWS.includes(key) || (key === "Energy" && owner.IsSleeping);
    return now < before && FALLS.includes(key);
}

// 서버와 맞춘 뒤 이 PC에서 시간만 흘렀으면 그사이 주운 것([종류, 이름, 개수])을, 따로 한 것이 있으면 null을 돌려줍니다.
function foundWhileIdle(json) {
    try {
        const before = JSON.parse(localStorage.getItem(SYNCED + user)), now = JSON.parse(json), found = [];
        for (const kind of FOUND) {
            for (const [name, count] of Object.entries(now[kind])) {
                const had = before[kind][name] ?? 0;
                if (count <= had) continue;
                found.push([kind, name, count - had]);
                before[kind][name] = count;
            }
        }
        return now.AgeMinutes - before.AgeMinutes <= MAX_IDLE_MINUTES && isIdle(before, now) ? found : null;
    } catch {
        return null; // 맞춘 적이 없거나 깨진 세이브
    }
}

function addFound(json, found, sign = 1) {
    if (found.length === 0) return json;
    const save = JSON.parse(json);
    for (const [kind, name, count] of found) save[kind][name] = (save[kind][name] ?? 0) + count * sign;
    return JSON.stringify(save);
}

let pocket = []; // 주웠지만 아직 서버에 없는 것. 이어받는 세이브에 더합니다.
function settle(json) {
    const found = foundWhileIdle(json);
    pocket = found ?? [];
    if (found) localStorage.setItem(SYNCED + user, json);
}

// 다른 기기에서 하는 동안(저장한 지 10분까지)은 시간만 흐른 것을 올리지 않습니다. 올리면 그 기기가 저장할 때마다 세이브가 다르다고 묻습니다.
// PC를 누르면 이제 PC에서 하는 것이므로 평소대로 올립니다.
const QUIET_TIME = 600000;
let quietUntil = 0;
addEventListener("click", (e) => { if (!e.target.closest(".title-layout")) quietUntil = 0; }, true);

// 다른 기기가 저장했는지 보고, 그랬으면 웹판이 맞추게 합니다. 몬스터볼 위에서 커서를 움직이거나 몬스터볼로 돌아올 때 pc.js가 부릅니다.
// 산책이나 게임 중에 세이브를 바꾸면 하던 것이 끊기므로 몬스터볼일 때만 합니다.
const LOOK_REST = 20000; // 서버는 20초에 한 번까지만 봅니다.
let nextLook = 0;
let theirs = null; // 맞추는 동안 웹판에 건넬 서버 세이브 ("버전\n세이브")
const isResting = () => document.querySelector(".pet-device > .pet-stage") && !document.querySelector(".pet-ceremony");
const versionOf = (save) => parseInt(save) || 0;
const knownVersion = () => Number(localStorage.getItem(VERSION + user));

window.pcSync = async () => {
    if (!user || performance.now() < nextLook || !isResting()) return;
    nextLook = Infinity;
    try {
        const save = await call("load"); // 읽고 나면 nextLook이 20초 뒤가 됩니다.
        if (versionOf(save) === knownVersion()) return;
        for (let i = 0; i < 2; i++) {
            if (i > 0) await new Promise((done) => setTimeout(done, 1100)); // 마지막으로 올린 세이브 그대로면 웹판이 넘어갑니다. 1초 지나면 나이가 달라집니다.
            if (!isResting()) { nextLook = 0; return; }
            theirs = save;
            await page.invokeMethodAsync("OnPageHidden"); // 웹판이 아래의 save와 load를 차례로 부릅니다.
            if (theirs === null) return;
            theirs = null;
        }
    } catch {
        nextLook = performance.now() + LOOK_REST; // 인터넷이 없음
        theirs = null;
    }
};

export async function load() {
    const save = theirs ?? await call("load"), found = pocket;
    theirs = null;
    pocket = [];
    if (versionOf(save) === knownVersion() || !save) return save;
    quietUntil = found.length > 0 ? 0 : performance.now() + QUIET_TIME; // 더한 것이 있으면 서버에도 올라가야 합니다.
    const start = save.indexOf("\n") + 1;
    return save.slice(0, start) + addFound(save.slice(start), found);
}

export async function save(json, expected) {
    // 맞추는 중에는 서버를 기다리지 않고 바로 답합니다. 기다리는 사이에 시간이 흐르면 방금 적어 둔 세이브와 또 달라집니다.
    if (theirs !== null) {
        settle(json);
        return -versionOf(theirs);
    }
    const found = foundWhileIdle(json);
    if (found?.length === 0 && performance.now() < quietUntil) {
        if (versionOf(await call("load")) === expected) return expected; // 서버가 그대로면 올린 것으로 칩니다.
    } else {
        const version = await call("save", json, expected);
        if (version > 0 || -version === knownVersion()) return version; // 번호가 같으면 인터넷 없이 켜서 웹판이 아직 번호를 모르는 것입니다.
    }
    // 다른 기기가 먼저 저장했습니다. 이번 저장은 실패로 끝내고 몬스터볼일 때 맞춥니다. 산책이 길어져도 묻지 않게, 여기까지 흐른 시간은 맞춘 것으로 적습니다.
    if (found) localStorage.setItem(SYNCED + user, addFound(json, found, -1));
    nextLook = 0;
    setTimeout(window.pcSync);
    throw new Error("other-device");
}

export const rankLoad = (name, season, limit) => call("rankLoad", name, season, limit);
export const rankTop = (name, season, limit) => call("rankTop", name, season, limit);
export const rankMine = (name, seasons) => call("rankMine", name, seasons);

export async function rankSave(name, season, json, onlyBetter) {
    try {
        return await call("rankSave", name, season, json, onlyBetter);
    } catch (error) {
        return error.message || "unknown";
    }
}
