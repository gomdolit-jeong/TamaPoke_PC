// PC판: 웹판의 js/cloud.js 자리에 들어가는 파일입니다. 함수 이름과 돌려주는 값은 웹판과 같습니다.
// 구글이 앱 안의 웹 화면 로그인을 막아서, 로그인과 서버 저장은 PC 프로그램이 대신 합니다. (Utils/Cloud/WebCloud.cs)
const HOST = "https://pc.tamapoke.example/cloud/";

async function call(name, ...args) {
    const response = await fetch(HOST + name, { method: "POST", body: JSON.stringify(args) });
    const { value, error } = await response.json();
    if (error) throw new Error(error);
    return value ?? null;
}

let page;

function changeUser(uid) {
    localStorage.removeItem("pc.guest"); // 게스트로 바로 들어가기 표시 (pc.js)
    return page.invokeMethodAsync("OnAuthChanged", uid);
}

export async function init(dotnet) {
    page = dotnet;
    const uid = await call("init");
    page.invokeMethodAsync("OnAuthChanged", uid);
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

export const load = () => call("load");
export const save = (json, expected) => call("save", json, expected);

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
