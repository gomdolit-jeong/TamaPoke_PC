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
