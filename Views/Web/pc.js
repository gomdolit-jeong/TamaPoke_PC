// 게임 창(GameWindow)과 웹 화면을 이어 줍니다. 웹판 파일은 고치지 않고, 화면이 열릴 때마다 맨 먼저 실행됩니다.
// PC로 보내는 알림은 "종류:내용"이고, PC가 부르는 함수는 이름이 pc로 시작합니다.
(() => {
    const post = (kind, text = '') => window.chrome.webview.postMessage(kind + ':' + text), $ = selector => document.querySelector(selector);
    const query = new URLSearchParams(location.search), isQuiet = query.has('quiet'); // 새 포켓몬을 넣으려고 조용히 다시 연 화면 (아래 pcNews)
    if (location.pathname === '/index.html') history.replaceState(null, '', query.get('r') || '/');

    // ===== 세이브: 브라우저 저장소 대신 PC의 web-save.json에 둡니다. (WebSaveStore.cs) =====
    // 게임이 시작되기 전에 다 읽어 와야 해서 기다렸다 받습니다. 쓸 때마다 번호를 붙여, 다시 불러올 때 PC가 빠뜨린 것 없이 답하게 합니다.
    let seq = Number(sessionStorage.getItem('pc.seq') ?? 0);
    const request = new XMLHttpRequest();
    request.open('GET', 'https://pc.tamapoke.example/store?seq=' + seq, false);
    try { request.send(); } catch { /* 아래에서 다시 엽니다. */ }
    if (request.status !== 200) {
        // 빈 세이브로 시작해서 있던 것을 덮어쓰지 않도록, 저장소를 막고 다시 열어 달라고 합니다.
        Object.defineProperty(window, 'localStorage', { get() { throw new Error('store-failed'); } });
        post('store-failed');
        return;
    }
    const saved = new Map(Object.entries(JSON.parse(request.responseText)));
    const write = (key, value) => {
        if (value === null) saved.delete(key); else saved.set(key, value);
        sessionStorage.setItem('pc.seq', ++seq);
        post('store', JSON.stringify([seq, key, value]));
        if (/^tamapoke\.save(\.user\.|$)/.test(key)) reloadIfQuiet();
    };
    const store = {
        getItem: key => saved.get(String(key)) ?? null,
        setItem: (key, value) => write(String(key), String(value)),
        removeItem: key => write(String(key), null),
        clear: () => [...saved.keys()].forEach(key => write(key, null)),
        key: index => [...saved.keys()][index] ?? null,
        get length() { return saved.size; },
    };
    Object.defineProperty(window, 'localStorage', { value: store });

    // ===== 브라우저 기능 가운데 PC가 대신하는 것: 알림은 트레이 풍선, 세이브 내보내기는 저장 창 =====
    let tamaPoke;
    Object.defineProperty(window, 'tamaPoke', {
        get: () => tamaPoke,
        set: api => {
            const { playNotes } = api;
            tamaPoke = Object.assign(api, {
                playNotes: notes => { if (!isQuiet || !isEntering) playNotes(notes); }, // 조용히 다시 열 때는 시작하는 소리를 내지 않습니다.
                requestNotificationPermission: async () => true,
                notify: (...texts) => post('notify', JSON.stringify(texts.map(text => text.replace(/\p{Extended_Pictographic}\uFE0F?/gu, '').trim()))), // 윈도우 알림에는 도트 그림을 넣을 수 없어 이모지를 뺍니다.
                downloadText: (fileName, text) => post('export', JSON.stringify([fileName, text])),
            });
        },
    });

    // ===== 이모지 대신 도트 그림 =====
    // 웹판은 이모지를 글자로 쓰므로, 그 글자들만 도트 그림으로 된 글꼴로 나오게 합니다. (그림은 Tools/make-icons.mjs, 그림이 없는 이모지는 윈도우 이모지로 나옴)
    const ICON_FONT = '"TamaPoke Icons", ';
    const iconFont = new FontFace('TamaPoke Icons', 'url(https://pc.tamapoke.example/icons.ttf)', { weight: '1 1000', unicodeRange: 'U+2300-2BFF, U+1F000-1FAFF' });
    document.fonts.add(iconFont);
    iconFont.load().catch(() => { });
    addEventListener('DOMContentLoaded', () => { document.body.style.fontFamily = ICON_FONT + getComputedStyle(document.body).fontFamily; });
    const canvasFont = Object.getOwnPropertyDescriptor(CanvasRenderingContext2D.prototype, 'font');
    Object.defineProperty(CanvasRenderingContext2D.prototype, 'font', { ...canvasFont, set(font) { canvasFont.set.call(this, font.replace('px ', 'px ' + ICON_FONT)); } });

    // 브라우저 이야기인 문구는 PC에 맞는 말로 바꿔 줍니다. (나머지는 웹판 문구 그대로)
    const PC_TEXTS = {
        ko: {
            'web.guest.note': '게스트 세이브는 이 PC에만 저장되고, 구글 계정 세이브와는 따로예요.',
            'web.settings.notify.hint': '창을 작게 해 두었거나 산책 중일 때 배고픔, 야생 포켓몬 등을 윈도우 알림으로 알려 줘요.',
        },
        en: {
            'web.guest.note': 'Guest saves stay on this PC only and are separate from your Google account save.',
            'web.settings.notify.hint': 'Get a Windows notification for hunger, wild Pokémon and more while the window is minimized or your Pokémon are out on a walk.',
        },
    };
    const webFetch = window.fetch;
    window.fetch = async (...args) => {
        const address = String(args[0]?.url ?? args[0]);
        if (address.startsWith('https://pc.tamapoke.example/cloud/')) {
            cloudCalls++;
            try { return await webFetch(...args); } finally { cloudCalls--; cloudAt = performance.now(); }
        }
        // 포켓몬 목록에는 PC가 새로 받아 둔 포켓몬까지 더해져 있습니다. (NewSprites.cs)
        const list = /\bdata\/((?:pokemon|forms)\.json)/.exec(address)?.[1];
        const added = list && await webFetch('https://pc.tamapoke.example/data/' + list).catch(() => null);
        if (added?.ok) return added;

        const response = await webFetch(...args);
        const language = /\/lang\/(\w+)\.json/.exec(response.url)?.[1];
        return response.ok && PC_TEXTS[language] ? Response.json({ ...await response.json(), ...PC_TEXTS[language] }) : response;
    };

    // ===== 새 포켓몬 넣기 =====
    // 웹 화면은 포켓몬 목록을 열 때 한 번만 읽습니다. 그래서 PC가 새 포켓몬을 받으면(pcNews) 몬스터볼을 한동안 만지지 않을 때, 세이브를 막 쓴 뒤에 다시 엽니다.
    // 서버에 저장하는 도중에 다시 열면 어느 세이브가 새것인지 헷갈리므로, 주고받기가 끝나고 조금 지난 뒤에 합니다.
    const CLOUD_REST = 3000;
    let quietTime = null, touchedAt = performance.now(), cloudCalls = 0, cloudAt = -CLOUD_REST;
    for (const name of ['pointerdown', 'click', 'keydown', 'wheel']) addEventListener(name, () => { touchedAt = performance.now(); }, true);
    window.pcNews = time => { quietTime = time; };
    const reloadIfQuiet = () => {
        const now = performance.now();
        if (quietTime === null || shape !== 'round' || $('.pet-ceremony')) return;
        if (now - touchedAt >= quietTime && !cloudCalls && now - cloudAt >= CLOUD_REST) post('reload');
    };

    // ===== 창 모양에 맞는 배치 (pc.css) =====
    // 이 스크립트는 <html>이 생기기 전에 실행될 수 있어서, 생긴 뒤에 스타일을 붙입니다.
    const prepare = () => {
        const style = document.createElement('style');
        style.textContent = PC_CSS;
        document.documentElement.append(style);
        document.documentElement.classList.add('pc-switching');
    };
    if (document.documentElement) prepare();
    else new MutationObserver((_, waiter) => { if (document.documentElement) { waiter.disconnect(); prepare(); } }).observe(document, { childList: true });

    // 지금 화면에 맞는 창 모양 (GameShape). 불러오는 중이면 그대로 둡니다.
    let shape = '', isEntering = true;
    const shapeNow = () => {
        if ($('.walk-layer')) return 'walk';
        if ($('.pet-device')) return $('.pet-device > .pet-stage') ? 'round' : $('.pet-device > .game-arena') ? 'board' : 'card';
        if ($('.title-layout')) return isEntering || $('.title-login:disabled') ? shape : 'wide';
        return $('.page > *') && !$('.pet-loading') ? 'wide' : shape;
    };

    let foundText = '', isMuted = null, wasCeremony = false;
    const update = () => {
        const now = shapeNow();
        if (now !== shape) {
            document.documentElement.classList.remove('pc-' + shape);
            document.documentElement.classList.add('pc-' + now, 'pc-switching'); // PC가 창 모양을 바꾸고 pcReady를 부를 때까지 가립니다.
            shape = now;
            post('shape', now);
        }
        if ($('.pet-device')) isEntering = false;
        sendMenu();
        fitName();
        const isCeremony = !!$('.pet-ceremony'); // 진화, 작별 장면이 시작되면 메뉴를 접습니다.
        if (isCeremony && !wasCeremony) post('key', 'fold');
        wasCeremony = isCeremony;

        const text = $('.walk-toast')?.textContent ?? '';
        if (text !== foundText) { foundText = text; if (text) post('found', text); }

        const sound = soundButton();
        const isOff = sound?.ariaPressed === 'true';
        if (sound && isOff !== isMuted) { isMuted = isOff; post('mute', isOff ? 'on' : 'off'); }
    };
    new MutationObserver(update).observe(document, { childList: true, subtree: true, characterData: true });

    // 이름이 길면 양 끝이 원 밖으로 잘리지 않게 글자를 줄입니다.
    const NAME_SIZE = 17, NAME_WIDTH = 146, ruler = document.createElement('canvas').getContext('2d');
    let fittedName = '';
    const fitName = () => {
        const name = $('.pet-header h1'), text = name && name.textContent + ' ' + ($('.pet-level')?.textContent ?? '');
        if (!name || text === fittedName) return;
        fittedName = text;
        const style = getComputedStyle(name);
        ruler.font = `bold ${NAME_SIZE}px ${style.fontFamily}`;
        ruler.letterSpacing = style.letterSpacing;
        document.documentElement.style.setProperty('--pc-name-size', NAME_SIZE * Math.min(1, NAME_WIDTH / ruler.measureText(text).width) + 'px');
    };
    document.fonts.addEventListener('loadingdone', () => { fittedName = ''; fitName(); }); // 글꼴이 바뀌면 너비도 달라짐
    window.pcReady = () => requestAnimationFrame(() => document.documentElement.classList.remove('pc-switching'));

    // ===== 켤 때 시작 화면 건너뛰기 =====
    // 구글 계정은 다 불러온 뒤 "이어하기"를, 게스트로 하던 사람은 게스트 버튼을 대신 눌러 줍니다.
    // 처음 하는 사람이거나 계정을 불러오지 못했으면 시작 화면을 보여 줍니다.
    const GUEST_KEY = 'pc.guest'; // 로그인하거나 로그아웃하면 cloud.js가 지웁니다.
    const entering = setInterval(() => {
        if (!isEntering) { clearInterval(entering); return; }
        if (!$('.title-layout')) return;
        if ($('.title-signout')) $('.title-login').click();
        else if ($('.title-login:disabled')) return;
        else if (store.getItem(GUEST_KEY)) $('.title-guest').click();
        else { isEntering = false; update(); }
    }, 100);
    addEventListener('click', e => { if (e.target.closest('.title-guest')) store.setItem(GUEST_KEY, '1'); }, true);

    // ===== PC의 버튼, 메뉴, 단축키 =====
    const menuButton = icon => [...document.querySelectorAll('nav.pet-menu > button')].find(item => item.textContent.trim().startsWith(icon));
    const soundButton = () => $('.pet-menu img[src*="icon_sound_"]')?.closest('button');
    const press = button => { if (!button || button.disabled) return false; button.click(); return true; };
    window.pcSound = () => press(soundButton());
    window.pcSettings = () => press(menuButton('⚙'));
    window.pcWalk = () => press($('.walk-controls button:last-child') ?? menuButton('🌿')); // 산책 중이면 돌아오기
    addEventListener('contextmenu', e => { e.preventDefault(); post('key', 'menu'); }, true);
    addEventListener('keydown', e => {
        if (e.code === 'Escape' && shape === 'round') post('key', 'fold');
        const key = { KeyO: 'settings', KeyU: 'update', KeyW: 'walk' }[e.code];
        if (!key || !e.ctrlKey || e.altKey || e.shiftKey || e.metaKey) return;
        e.preventDefault();
        if (!e.repeat) post('key', key);
    }, true);

    // 넓은 창의 ✕: 끝내는 쪽 버튼을 대신 눌러 한 걸음씩 몬스터볼로 돌아옵니다. (하는 중 → 일시정지 → 그만두기 → 결과 → 돌아가기)
    // 누를 것이 없으면(시작 화면, 불러오는 중) PC가 프로그램을 끝낼지 묻습니다.
    window.pcBack = () => press($('.walk-controls button:last-child') ?? $('.survival-overlay .survival-buttons button:last-child') ?? $('.survival-pause, .defense-pause'));

    // ===== 끌어서 창 옮기기: 몬스터볼은 안쪽 어디나, 카드는 머리띠와 제목 =====
    // 포켓몬도 끌면 창이 움직이고, 그냥 누르면 쓰다듬기입니다.
    const DRAG_START = 4;
    let from = null, isMoving = false;
    addEventListener('pointerdown', e => {
        const isHandle = shape === 'round' ? !e.target.closest('button:not(.pet-actor), a, input, select')
            : (shape === 'card' || shape === 'board') && e.target.closest('.pet-header, .pet-panel-header') && !e.target.closest('button, a, input, select');
        from = e.button === 0 && isHandle ? { x: e.screenX, y: e.screenY } : null;
        isMoving = false;
        if (e.button === 0 && shape === 'round') post('key', 'fold'); // 몬스터볼을 누르면 옆에 띄운 메뉴를 접습니다.
    }, true);
    addEventListener('pointermove', e => {
        if (!from || !(e.buttons & 1)) return;
        const dx = e.screenX - from.x, dy = e.screenY - from.y;
        if (!isMoving && Math.hypot(dx, dy) < DRAG_START) return;
        isMoving = true;
        from = { x: e.screenX, y: e.screenY };
        post('move', dx + ',' + dy);
    }, true);
    addEventListener('pointerup', () => { from = null; }, true);
    addEventListener('click', e => { if (isMoving) { isMoving = false; e.stopImmediatePropagation(); e.preventDefault(); } }, true); // 끌고 놓은 것은 누른 것이 아님

    // ===== 몬스터볼 옆에 뜨는 메뉴 (BallMenu.xaml) =====
    // 웹판 메뉴의 버튼을 차례대로 알려 주면 PC가 작은 창에 그리고, 고르면 pcPress로 그 버튼을 대신 누릅니다. 웹판에 버튼이 늘면 저절로 따라갑니다.
    // 스크롤해서 다 볼 수 있으니 더보기는 빼고, 소리는 테두리에 버튼이 있어서 뺍니다.
    const UPDATE_TEXTS = { ko: '업데이트', en: 'Updates' }; // PC에만 있는 줄
    const sentIcons = new Set();
    let menuItems = [], sentMenu = '';

    // 메뉴 창은 웹 화면의 글꼴을 쓸 수 없으므로, 여기서 그린 그림을 보냅니다.
    const ICON_SIZE = 36, ICON_DOT = 4; // 9점짜리 그림의 한 점을 4px로 (글자 크기는 한 점의 7배, 글줄은 위에서 7점)
    const sendIcon = async (name, image) => {
        if (sentIcons.has(name)) return;
        sentIcons.add(name);
        const canvas = document.createElement('canvas'), paint = canvas.getContext('2d');
        canvas.width = canvas.height = ICON_SIZE;
        try {
            if (image) {
                await image.decode();
                paint.drawImage(image, 2, 2, ICON_SIZE - 4, ICON_SIZE - 4);
            } else {
                await iconFont.loaded.catch(() => { }); // 못 불러왔으면 윈도우 이모지로 그림
                paint.font = `${ICON_DOT * 7}px sans-serif`;
                paint.fillText(name, 0, ICON_DOT * 7);
            }
            post('icon', JSON.stringify([name, canvas.toDataURL().split(',')[1]]));
        } catch { sentIcons.delete(name); }
    };

    const sendMenu = () => {
        const nav = $('nav.pet-menu'), ask = $('.pet-menu-confirm'), sound = soundButton(), rows = [], items = [];
        if (!nav || shape !== 'round') return;
        let hasLine = false;
        const add = (text, icon, button, isOn) => {
            rows.push({ text, icon, hasLine, isOn, index: isOn === undefined ? null : items.push({ text, button }) - 1 });
            hasLine = false;
        };
        for (const item of (ask ?? nav).querySelectorAll('hr, p, button')) { // 놔줄지 물을 때는 묻는 말과 예/아니요만
            if (item.matches('hr')) hasLine = true;
            if (item.matches('hr, .menu-more') || item === sound) continue;
            const text = (item.querySelector('.menu-label') ?? item).textContent.trim(), image = item.querySelector('img');
            const icon = image?.getAttribute('src') ?? item.querySelector('.menu-icon')?.textContent.trim() ?? '';
            if (icon) sendIcon(icon, image);
            if (text) add(text, icon, item, item.matches('button') ? !item.disabled : undefined);
        }
        if (!ask) {
            hasLine = true;
            sendIcon('⬇️');
            add(UPDATE_TEXTS[document.documentElement.lang] ?? UPDATE_TEXTS.ko, '⬇️', null, true);
        }
        menuItems = items;
        const menu = JSON.stringify(rows);
        if (menu !== sentMenu) { sentMenu = menu; post('menu', menu); }
    };
    window.pcPress = (index, text) => {
        const item = menuItems[index];
        if (item?.text !== text) return false; // 고르는 사이에 메뉴가 바뀜
        if (item.button) return press(item.button);
        post('key', 'update');
        return true;
    };
    window.pcFolded = () => press($('.pet-menu-confirm button:last-child')); // 메뉴를 접으면 묻던 것(놔주기)은 "아니요"로
})();
