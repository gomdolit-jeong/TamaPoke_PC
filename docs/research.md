# 조사 및 설계 기록

### [2026-12-17] PC판 구글 로그인 클라우드 세이브 (Google OAuth 데스크톱 + Firebase Auth/Firestore REST)
- **핵심 결론 및 설계 방향:** 기본 브라우저 + 루프백(`http://127.0.0.1:{포트}`) + PKCE(S256)로 구글 `id_token`을 받고, `identitytoolkit accounts:signInWithIdp`로 웹판과 같은 Firebase uid로 로그인합니다. 이후에는 Firebase refresh token(`securetoken.googleapis.com/v1/token`)만 DPAPI로 암호화해 보관하고, Firestore REST로 웹판과 같은 `saves/{uid}` 문서(`data`, `version`, `savedAt`)를 읽고 씁니다.
- **동시성:** 쓰기는 `documents:commit`에 `currentDocument.updateTime`(처음 저장이면 `exists:false`) 조건을 붙여, 읽은 뒤 다른 기기가 저장했으면 실패(400 FAILED_PRECONDITION / 409 ALREADY_EXISTS)하게 합니다. `savedAt`은 `updateTransforms`의 `setToServerValue: REQUEST_TIME`으로 넣습니다. 판단 규칙은 웹판 `CloudSave`와 같습니다(서버 그대로면 올리기, 내 쪽만 그대로면 받기, 둘 다 바뀌면 묻기).
- **적용 근거/주의사항:**
  - 구글 콘솔에서 "데스크톱 앱" OAuth 클라이언트가 필요하고, 구글은 PKCE를 써도 `client_secret`을 요구합니다(설치형 앱의 비밀값은 기밀로 취급하지 않음). 공개 저장소에는 넣지 않고 빌드 때 넣습니다.
  - Firebase가 데스크톱 클라이언트의 `id_token`을 거부(`INVALID_IDP_RESPONSE`)하면, Firebase 콘솔 > Authentication > Google 제공업체의 "외부 프로젝트의 클라이언트 ID 허용 목록"에 그 클라이언트 ID를 추가합니다.
  - Firestore REST의 `integerValue`는 문자열로 옵니다. `updateTime`은 받은 문자열 그대로 조건에 다시 씁니다. 문서가 없으면 404입니다.
  - API 키에 HTTP 리퍼러 제한이 걸려 있으면 데스크톱 요청이 403으로 막힙니다. OAuth 동의 화면이 "테스트" 상태면 등록한 테스트 계정만 로그인할 수 있습니다.
  - Firebase refresh token은 기간 만료가 없고 계정 삭제/비활성화 등으로만 무효화됩니다. 무효화되면 다시 로그인하게 합니다.
  - 세이브 형식은 웹판 기준입니다. PC→웹 변환은 서버에 있던 웹 세이브 위에 PC가 가진 값만 덮어써서 웹 전용 값(생존 모드, 대전 등)을 지킵니다. PC는 파티 첫 칸에 대표 포켓몬을 두고 웹은 두지 않으며, 모습은 `SpriteFileName`(`p0025_Shiny.bin`)과 `SpriteForm`(`Shiny`)으로 서로 바꿉니다.

### [2026-12-26] PC판 화면을 웹판과 같게 맞추는 방법 비교 (WebView2 / BlazorWebView / WPF, .NET 9)
- **핵심 결론 및 설계 방향:** 웹판 배포 파일을 PC 창의 WebView2에 `SetVirtualHostNameToFolderMapping`으로 띄우는 방식을 추천합니다. 웹 코드를 거의 고치지 않고 화면·규칙·모드가 항상 같아집니다. 트레이와 바탕화면 산책은 WPF로 남깁니다. **인터넷 없이도 플레이할 수 있어야 합니다**(사용자 요구, 2026-12-26). (2026-12-26 채택: `Views/Web/`, `Utils/Web/`)
- **적용 근거/주의사항:**
  - 시험 결과(웹판 4152834, WebView2 159): `WebSaveConverter.ToWeb` 결과를 localStorage `tamapoke.save`에 넣으면 PC 세이브가 웹 화면에서 그대로 열립니다. 가상 주소와 사용자 데이터 폴더가 같으면 다시 켜도 남습니다. 시작 화면까지 약 2초, 메모리는 WebView2가 약 360MB를 더 씁니다(지금 PC판 대기 화면은 약 160MB).
  - 인터넷 없이: `--host-resolver-rules="MAP * ~NOTFOUND"`로 외부 접속을 막고 시험했습니다. 돌보기, 미니게임 4종, 도감, 파티, 가방, 야생 배틀, 체육관, 서바이벌, 디펜스, 산책, 다시 켜기까지 모두 동작했습니다. 대전, 순위, 구글 로그인, 서버 저장만 인터넷이 필요합니다.
  - 웹판은 그림을 `raw.githubusercontent.com`에서 받으므로 그대로 쓰면 인터넷 없이 그림이 안 나옵니다. 이 주소의 요청을 `WebResourceRequested`로 가로채, PC의 `PokemonSprites/*.bin`에서 `AnimData.xml`과 `*-Anim.png`를 만들어 답하면 됩니다. 모션 번호가 같고, 경로와 파일 이름은 웹판 `data/forms.json`으로 잇습니다.
  - PC의 `.bin`에 없는 것: 표정 초상화, `*-Offsets.png`, 때리는 순간(`HitFrame`). 없어도 게임은 됩니다. 초상화는 서 있는 그림에서 얼굴을 잘라 대신했습니다. 제대로 넣으려면 이미지 업데이트 때 함께 저장해야 합니다. 글꼴(Jua)도 프로그램에 넣어야 합니다.
  - 웹판 `js/cloud.js`는 로그인 도구를 인터넷에서 받으므로, 그대로 쓰면 인터넷이 없을 때 계정 세이브 대신 게스트로만 들어갑니다. 함수 이름이 같은 PC용 파일로 바꿔 저장해 둔 로그인을 알려 주면 계정 세이브로 이어지고, 다시 연결되면 올라갑니다(가짜 서버로 시험, 실제 계정은 안 함).
  - 구글은 내장 웹뷰 안의 로그인을 막습니다(문서 조사, 직접 시험은 안 함). 지금처럼 기본 브라우저로 받은 `id_token`을 웹 쪽에 넘겨 `signInWithCredential`로 로그인해야 합니다.
  - 산책과 업데이트 창: `RoamingPet`과 `UpdateProgressWindow`는 게임 화면과 별개의 WPF 창이라 고치지 않고 그대로 쓸 수 있습니다(시험판에서 확인). 웹 화면의 산책 시작/끝, 주운 아이템, Ctrl+O/U/W는 `postMessage`로 PC 쪽에 알립니다. 산책 중에는 웹 화면이 숨겨져 시계가 몇 초씩 밀리므로 `--disable-background-timer-throttling`이 필요합니다. 숨은 화면이 코어 하나의 17%쯤을 쓰므로, 적용할 때는 산책 배경을 그리지 않게 줄여야 합니다.
  - 폴더 매핑은 `.br` 파일에 `Content-Encoding`을 붙이지 않으므로 압축하지 않은 파일을 씁니다.
  - BlazorWebView는 `IJSInProcessRuntime`(웹판 `MiniGameStage.razor`에서 사용)을 지원하지 않고, 화면을 공용 라이브러리로 나눠야 합니다.
  - 투명 창(`AllowsTransparency`) 안에는 WebView2를 넣기 어렵습니다. 지금 같은 동그란 창은 창 두 개를 겹쳐 만들 수 있습니다(맨 아래 "동그란 창" 항목).
  - .NET 9 지원은 2026-11-10에 끝났습니다. 런타임이 없는 PC에서는 `net9.0-windows` 빌드가 켜지지 않습니다.

### [2026-12-26] 웹 화면을 지금처럼 동그란 창으로 보여 주는 방법 (WebView2 1.0.2903 / WPF)
- **핵심 결론 및 설계 방향:** 가능합니다. 웹 화면 창을 `SetWindowRgn`으로 동그랗게 자르고, 그 위에 몬스터볼 테두리와 버튼만 그린 투명 WPF 창을 겹칩니다. 평소에는 동그란 창이고, 도감·파티·배틀 등은 카드(400×620), 서바이벌·디펜스는 넓은 창으로 바뀝니다. 웹판 파일은 고치지 않고 PC에서 CSS와 스크립트만 덧붙입니다. (2026-12-26 채택: WebView2 1.0.4443.33)
- **적용 근거/주의사항:**
  - `SetWindowRgn`은 가장자리를 부드럽게 다듬지 못합니다. 웹 화면 원(지름 292)을 테두리 안쪽(지름 288)보다 조금 크게 잘라 테두리로 가립니다. 단위가 물리 픽셀이라 창 크기나 화면 배율이 바뀌면 다시 잘라야 합니다.
  - 창 투명도: WPF는 투명 창이 아니면 `WS_EX_LAYERED`를 스스로 지웁니다. `WM_STYLECHANGING`을 먼저 받아(`handled = true`) 지켜야 `SetLayeredWindowAttributes`가 유지됩니다.
  - `AddScriptToExecuteOnDocumentCreatedAsync`의 스크립트는 `<html>`이 생기기 전에 실행될 수 있어, 스타일은 문서가 생긴 뒤에 붙입니다.
  - 웹판의 휴대폰 배치는 "더보기"를 열어야 놔주기 확인을 보여 주므로, 동그란 화면에서는 따로 보이게 해야 합니다.
  - 가만히 둘 때 CPU는 지금 PC판과 비슷합니다(둘 다 코어 하나의 약 15%). 메모리는 171MB에서 약 440MB로 늘어납니다.
  - 다른 방법인 `WebView2CompositionControl`은 가장자리가 부드럽지만, 화면을 캡처해 옮기는 방식이라 부담이 크고 새 NuGet 패키지가 필요합니다(문서 조사, 직접 시험은 안 함).
  - 적용하면서 알게 된 것:
    - WebView2를 숨겨 둔 동안 창 크기가 바뀌면 웹 화면은 옛 크기로 남습니다. 다시 보일 때 `HwndHost.UpdateWindowPos()`를 직접 부릅니다.
    - WebView2 이벤트 안에서 바로 다른 창(`ShowDialog`)을 띄우면 멈춥니다. `Dispatcher.BeginInvoke`로 미룹니다.
    - 숨은 웹 화면은 산책하는 동안에도 시계가 고르게 흘러야 하므로 `--disable-background-timer-throttling`을 켭니다.
    - 세이브는 브라우저 저장소가 아니라 `web-save.json`에 둡니다. 예전 `save.json`은 처음 한 번 읽기만 하고 고치지 않습니다.
  - 아직 확인하지 못한 것: 100%가 아닌 화면 배율, 모니터 여러 대.

### [2026-12-26] 몬스터볼 옆에 뜨는 메뉴 창 (WPF / WebView2 1.0.4443.33)
- **핵심 결론 및 설계 방향:** 웹판 메뉴(`nav.pet-menu`)의 버튼 목록을 `pc.js`가 PC로 보내면, PC가 몬스터볼 옆의 작은 창(`BallMenu`)에 스크롤되는 메뉴로 그립니다. 고르면 웹 화면의 그 버튼을 대신 누르므로, 웹판에 버튼이 늘면 저절로 따라갑니다.
- **적용 근거/주의사항:**
  - 메뉴 창은 `WS_EX_NOACTIVATE`라서 눌러도 키보드 초점이 게임에 남습니다. 대신 창이 비활성화되는 일이 없으므로, 접는 때는 직접 챙깁니다(몬스터볼 누르기, Esc, 다른 화면으로 바뀔 때, `Application.Deactivated`).
  - WPF는 이모지를 흑백으로만 그려서, 웹 화면의 canvas로 그린 PNG를 받아 씁니다.
  - 웹 화면에 `Focus()`를 부르면 뒤에 있던 창도 맨 앞으로 나옵니다. 우리 창이 앞에 있을 때만 부릅니다.

### [2026-12-26] 이모지 대신 도트 그림 글꼴 (WebView2 1.0.4443.33 / OpenType COLR v0)
- **핵심 결론 및 설계 방향:** 웹판은 이모지를 글자로 씁니다. 그 글자만 그리는 색 글꼴(`Views/Web/icons.ttf`)을 직접 만들어 글꼴 목록 맨 앞에 끼우면, 웹판 파일과 화면 구조를 건드리지 않고 모두 9×9 도트 그림으로 바뀝니다. 캔버스로 그리는 서바이벌·디펜스에도 그대로 적용됩니다. (`Views/Web/pc.js`)
- **적용 근거/주의사항:**
  - 그림은 `Tools/make-icons.mjs`에 글자로 찍어 두었고, `node Tools/make-icons.mjs`로 글꼴을 다시 만듭니다. `Tools/update-web.ps1`로 웹판을 새로 가져오면 그림이 없는 이모지를 알려 줍니다.
  - 글자 크기 14px에서 한 점이 2px입니다. 폭을 윈도우 이모지와 비슷하게(1.36em) 맞춰서 배치가 달라지지 않습니다.
  - `unicodeRange`에서 빈칸을 빼야 합니다. 넣으면 이 글꼴이 기준 글꼴이 되어 줄 높이가 바뀝니다. 가짜 굵은 글씨가 되지 않도록 굵기는 `1 1000`으로 등록합니다.
  - 윈도우 알림은 글꼴을 바꿀 수 없어서 이모지를 뺍니다.
  - 웹판도 ba2bd3b부터 같은 이름의 글꼴(`wwwroot/ui/icons.ttf`)을 스스로 등록합니다. 그 뒤의 웹판을 가져올 때는 PC판 글꼴(`pc.js`의 등록 부분, `Views/Web/icons.ttf`, `Tools/make-icons.mjs`)을 빼고, 메뉴 아이콘을 그릴 때 기다리는 `iconFont`를 웹판 글꼴로 바꿉니다. 두 글꼴은 점 크기와 그림 몇 개가 다릅니다.

### [2026-12-26] 대전 순위가 거절되던 까닭 (웹판 firestore.rules)
- **핵심 결론 및 설계 방향:** 예전 PC판에서 잡은 포켓몬은 유전자가 넷 다 100인데 서버 규칙은 0~31만 받아, 로그인해도 대전 창이 "불러오지 못했어요"가 됨. 순위에 올릴 때만 31로 맞추고(`WebCloud.RankSaveAsync`) 세이브는 그대로 둠.
- **적용 근거/주의사항:** 서버는 마지막으로 쓰고 10초가 지나야 대전 결과를 받으므로, 바뀐 것이 없으면 다시 쓰지 않음. 웹판은 7c05b08에서 고침(`ArenaRules.ArenaGene`). 순위에 올리는 값뿐 아니라 대전에서 싸우는 능력치도 31로 맞추므로, 그 전 웹판(f1e8b9d)을 묶은 PC판에서는 이런 포켓몬이 대전에서 웹판보다 세게 싸움. 웹판을 새로 가져오면 같아짐.

### [2026-12-26] 웹판에 새로 들어온 포켓몬을 저절로 받기 (SpriteCollab / raw.githubusercontent.com / WebView2 1.0.4443.33)
- **핵심 결론 및 설계 방향:** 하루 한 번 웹판 저장소의 `pokemon.json`, `forms.json`, `SpriteLoader.cs`(원본의 고정 커밋)를 읽고, 이 PC에 `.bin`이 없는 것만 그 커밋에서 하나씩 받아 `.bin`으로 만듭니다(`Utils/Web/NewSprites.cs`). 묶어 둔 목록은 고치지 않고, 웹 화면이 목록을 읽을 때 `.bin`까지 다 만든 것만 더해서 답합니다.
- **적용 근거/주의사항:**
  - 기록(`new_sprites.json`)은 그림 폴더에 둡니다. `Web` 폴더는 프로그램을 업데이트할 때 덮어씁니다.
  - 폴더에 연결한 주소에는 `WebResourceRequested`가 오지 않아서, 목록 요청만 `pc.js`가 PC 주소로 돌립니다.
  - 웹판은 목록을 열 때 한 번만 읽으므로 화면을 다시 열어야 들어갑니다. 5분 동안 만지지 않고 서버와 주고받는 중이 아닐 때, 세이브를 막 쓴 뒤에 엽니다. 서버에 저장하는 도중에 다시 열면 어느 세이브를 쓸지 묻는 창이 뜰 수 있습니다.
  - 속이 깨진 PNG는 GDI+가 거절하지만 WPF 디코더는 일부를 그냥 엽니다. 그래서 머리 표시와 크기만 직접 보고 나머지는 변환기(GDI+)에 맡깁니다.
  - raw.githubusercontent.com은 로그인 없는 요청의 제한 수치를 공개하지 않고 429를 줄 수 있어서, 하나씩 받다가 연결 문제가 생기면 멈추고 한 시간 뒤에 이어서 받습니다.
  - 이미 나간 PC판이 읽으므로 웹판에서 세 파일의 자리, `Id`·`HasSprite`, 모습 목록의 모양, `PMDCollab/SpriteCollab/커밋번호` 표기를 바꾸면 자동으로 받기가 멈춥니다. (게임은 받아 둔 것으로 그대로 됨)
  - 아직 확인하지 못한 것: 실제 인터넷에서 새 포켓몬을 받아 보는 것(가짜 서버로만 시험).
