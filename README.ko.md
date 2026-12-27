<div align="center">

# 🐾 TamaPoke PC (다마포케)

**윈도우 바탕화면에서 함께 사는 레트로 포켓몬 다마고치**

알을 부화시키고, 돌봐주고, 산책을 시키고, 체육관에 도전하고, 메가진화까지 — 작은 몬스터볼 위젯 하나로 즐겨보세요.

![Platform](https://img.shields.io/badge/platform-Windows-0078D6?style=flat-square)
![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?style=flat-square)
![WPF](https://img.shields.io/badge/UI-WPF-5C2D91?style=flat-square)
[![License](https://img.shields.io/badge/license-MIT-green?style=flat-square)](./LICENSE)

🌐 [English](./README.md) · **한국어** · 📘 [사용 설명서](./MANUAL.ko.md) · 🕹️ [웹 버전](https://tamapoke.gomdolit.com/)

<img src="./ScreenShot/Idle.jpg" width="300"/>&nbsp;&nbsp;<img src="./ScreenShot/battle.jpg" width="300"/>

</div>

---

## ✨ 주요 특징

| | | |
|:---:|:---:|:---:|
| 🥚 **육성과 진화**<br/><sub>부화, 밥 주기, 놀아주기, 재우기, 씻기.<br/>실제 시간에 따라 성장하고 진화합니다.</sub> | 🚶 **바탕화면 산책**<br/><sub>파티가 작업표시줄 위를 돌아다니며<br/>풀숲을 뒤져 아이템을 찾아옵니다.</sub> | ⚔️ **배틀과 체육관**<br/><sub>야생 배틀, 상태이상, 포획,<br/>그리고 9개 지방의 체육관 관장 64명.</sub> |
| 💎 **메가진화**<br/><sub>메가링을 얻고 메가스톤 조각을 모아<br/>배틀마다 한 번 메가진화!</sub> | 📖 **포켓몬 도감**<br/><sub>1,025마리 전체를 지방별로 정리.<br/>부화와 포획으로 채워 나가요.</sub> | 🌐 **한국어 / 영어**<br/><sub>포켓몬·기술 이름까지<br/>우클릭 메뉴에서 바로 바뀝니다.</sub> |
| 🔥 **서바이벌과 디펜스**<br/><sub>몰려오는 포켓몬 사이에서 10분 버티기,<br/>길을 지키는 25웨이브 디펜스.</sub> | 🏆 **대전과 순위**<br/><sub>다른 트레이너의 포켓몬과 겨루고<br/>주간 순위에 도전해요.</sub> | ☁️ **클라우드 세이브**<br/><sub>구글 계정으로 웹 버전과 이어서.<br/>인터넷이 없어도 키울 수 있어요.</sub> |

---

## 📸 스크린샷

| 메인 화면 | 밤에 잠자기 | 밥 먹기 |
|:---:|:---:|:---:|
| <img src="./ScreenShot/Idle.jpg" width="260"/> | <img src="./ScreenShot/Idle2.jpg" width="260"/> | <img src="./ScreenShot/eat.jpg" width="260"/> |
| **야생 배틀** | **메가진화** | **체육관 배지** |
| <img src="./ScreenShot/battle.jpg" width="260"/> | <img src="./ScreenShot/mega.jpg" width="260"/> | <img src="./ScreenShot/gym.jpg" width="260"/> |
| **포켓몬 도감** | **파티** | **가방과 메가스톤** |
| <img src="./ScreenShot/dex.jpg" width="260"/> | <img src="./ScreenShot/party.jpg" width="260"/> | <img src="./ScreenShot/bag.jpg" width="260"/> |

<div align="center">

**산책 모드 — 파티 포켓몬들이 작업표시줄 위를 돌아다녀요**

<img src="./ScreenShot/walking.jpg" width="600"/>

| 서바이벌 | 디펜스 |
|:---:|:---:|
| <img src="./ScreenShot/survival.jpg" width="380"/> | <img src="./ScreenShot/defense.jpg" width="380"/> |

| 게임 설정 | 통합 업데이트 |
|:---:|:---:|
| <img src="./ScreenShot/setting.jpg" width="260"/> | <img src="./ScreenShot/update.jpg" width="260"/> |

</div>

---

## 🚀 시작하기

1. [.NET 10 데스크톱 런타임](https://dotnet.microsoft.com/download/dotnet/10.0)을 설치합니다. (Windows 10 / 11, .NET 9가 이미 있으면 그대로 써도 됩니다)
2. [Releases](https://github.com/gomdolit-jeong/TamaPoke_PC/releases/latest)에서 최신 `TamaPoke_vX.X.X.X.zip`을 받아 원하는 곳에 압축을 풉니다.
3. `TamaPoke.exe`를 실행하고, 시작 화면에서 **게스트로 시작** 또는 **구글 로그인**을 고릅니다. (예전 버전에서 키우던 포켓몬이 있으면 바로 이어집니다)
4. 처음 실행하면 포켓몬 이미지를 받을지 물어봅니다. **예**를 누르면 업데이트 창이 알아서 받아옵니다. (몇 분 정도 걸려요)

> 게임 화면은 마이크로소프트 [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/)로 보여 줍니다. 윈도우 11과 업데이트한 윈도우 10에는 이미 들어 있어요.

> 진행 상황은 프로그램 폴더의 `web-save.json`에 자동 저장되고, 직전 세이브는 `web-save.bak.json`으로 백업됩니다. 예전 버전의 `save.json`은 처음 켤 때 옮겨 오고, 지우지 않아요.

> 🕹️ **웹 버전**: 브라우저에서 바로 플레이할 수 있어요 → **[https://tamapoke.gomdolit.com/](https://tamapoke.gomdolit.com/)**. 시작 화면이나 우클릭 메뉴의 **구글 로그인**으로 같은 계정에 로그인하면 PC와 웹이 같은 포켓몬을 이어서 키웁니다. 인터넷이 없을 때 PC에서 키우고, 연결되면 자동으로 올라가요.

---

## 🎮 플레이 방법

> 📘 기능별 자세한 설명은 **[사용 설명서](./MANUAL.ko.md)**를 참고하세요.

몬스터볼 위젯을 마우스 왼쪽 버튼으로 끌어서 바탕화면 어디에든 둘 수 있습니다.

### 돌봄 버튼
| 버튼 | 동작 |
|:---:|---|
| 🍎 | **밥 주기** — 열매를 골라 *포만감*을 채워요 |
| 🎮 | **놀아주기** — 미니게임으로 *행복도*를 올려요 |
| 🌙 | **재우기** — 푹 재워서 *기력*을 회복해요 |
| 🫧 | **씻기기** — 목욕으로 *청결도*를 유지해요 |

### 메뉴 (우클릭 또는 ☰)
몬스터볼을 **마우스 오른쪽 버튼**으로 누르면 옆에 작은 창으로 뜨고, 마우스 휠로 내리면 나머지가 보여요. ([항목별 설명](./MANUAL.ko.md#우클릭-메뉴))

<img src="./ScreenShot/menu.jpg" width="560"/>

⚔️ 배틀 · 🏆 대전 · 🔥 서바이벌 · 🛡️ 디펜스 · 🏅 체육관 · 📋 프로필 (능력치, 기술, 메달) · 📂 파티 · 🎒 가방 · 📖 도감 · 🌿 산책 · 🍃 자연으로 돌려보내기 · ⚙️ 설정 · 구글 로그인 · 🌐 언어 · ⬇️ 업데이트

### 트레이 메뉴와 단축키
| 메뉴 | 단축키 | 설명 |
|---|:---:|---|
| 다마포케 화면에 띄우기 | | 몬스터볼을 다시 앞으로 불러와요. 산책 중이면 산책을 끝내요 |
| 산책 모드 | `Ctrl` + `W` | 파티 포켓몬들이 바탕화면을 돌아다녀요 |
| 작업표시줄 위에서만 놀기 | | 산책하는 곳을 작업표시줄 위로 제한해요 |
| 게임 설정 | `Ctrl` + `O` | 이별 기준일, 산책 옵션, 알림, 부화 세대, 세이브 백업 |
| 사용 설명서 | | 인터넷 브라우저로 설명서를 열어요 |
| 다마포케 통합 업데이트 | `Ctrl` + `U` | 데이터·이미지 받기와 새 버전 확인 |
| 새 버전 알림 받기 | | 새 버전이나 새 이미지가 나오면 알려 줘요 |
| 완전히 종료하기 | | 모든 진행 상황을 저장하고 종료해요 |

<sub>단축키는 메인 화면이 선택되어 있을 때 동작합니다.</sub>

---

## 🌟 기능 자세히 보기

<details>
<summary><b>🥚 생애 주기와 진화</b></summary>

- 포만감·행복·기력·청결 4가지 상태를 관리합니다. 오래 돌보지 않으면 케어 실수가 쌓이고, 너무 오래 방치하면 가출할 수도 있어요.
- 켜 둔 시간 1시간에 1레벨씩 성장하고, 진화 레벨이 되면 진화합니다. (진화 보류 가능)
- 이로치, 암수 차이, 리전폼으로 태어날 수도 있어요.
- 이별 기준일이 되면 작별하고, 새로운 알과 함께 다시 시작합니다.
</details>

<details>
<summary><b>🚶 산책 모드</b></summary>

- 파티 포켓몬들이 바탕화면(또는 작업표시줄 위)을 돌아다닙니다. 크기는 설정에서 조절할 수 있어요.
- 산책 중에도 시간은 흐르지만, 상태가 일정 아래로는 떨어지지 않아 자리를 비워도 가출하지 않습니다. 파티 전체가 평소의 ⅓ 속도로 함께 성장해요.
- 가끔 풀숲에 뛰어들어 상처약, 몬스터볼, 메가스톤 조각 같은 아이템을 찾아옵니다.
- 메가진화할 수 있는 포켓몬은 산책 중에 가끔 몇 분 동안 메가진화해요. 마릿수와 크기는 산책을 나가기 전에 설정에서 정합니다.
</details>

<details>
<summary><b>⚔️ 배틀, 포획, 체육관</b></summary>

- 타입 상성, 자속 보정, 회피, 상태이상(화상·독·맹독·마비·잠듦·얼음)이 있는 턴제 배틀.
- 스피드가 빠른 쪽이 먼저 움직이고(느린 쪽에도 기회가 있어요), 울음소리·칼춤 같은 능력 변화 기술은 최대 ±6단계까지 능력치를 바꿉니다.
- 야생 포켓몬의 체력을 깎고 몬스터볼을 던져 포획하세요. 파티가 꽉 차 있으면 내보낼 멤버를 고를 수 있어요.
- 관동부터 팔데아까지 체육관 관장 64명에게 차례로 도전하고, 이긴 관장과는 재대결도 할 수 있습니다.
- 배틀에서 이기면 새 기술을 배울 수 있어요.
</details>

<details>
<summary><b>💎 메가진화</b></summary>

- 체육관 배지 8개를 모으면 **메가링**을 받습니다.
- 메가스톤 **조각 10개**를 모으면 스톤이 완성돼요. 조각은 야생 배틀, 체육관 승리, 산책에서 얻을 수 있고 대표·파티 포켓몬의 스톤이 잘 나옵니다.
- 배틀 중 **💎 메가진화** 버튼으로 배틀마다 한 번, 턴을 쓰지 않고 메가진화! 배틀이 끝날 때까지 메가 폼의 능력치와 타입이 적용됩니다.
- 이미지가 있는 모든 메가 폼을 지원합니다. *Legends Z-A*의 새로운 메가진화와 원시회귀도 포함돼요.
</details>

<details>
<summary><b>🔥 대전, 서바이벌, 디펜스</b></summary>

- **대전**: 다른 트레이너가 등록한 포켓몬이나 컴퓨터 트레이너와 겨루고 주간 점수를 올립니다. (인터넷과 구글 로그인 필요)
- **서바이벌**: 잡은 포켓몬의 진화 전 모습으로 10분 동안 버팁니다. 공격은 자동이고, 레벨이 오르면 기술과 강화를 골라요.
- **디펜스**: 길 옆에 포켓몬을 놓아 25웨이브를 막습니다. 같은 포켓몬 3마리를 모으면 합쳐서 진화해요.
- 서바이벌과 디펜스는 인터넷 없이도 할 수 있고, 로그인하면 기록이 주간 순위에 올라갑니다.
</details>

<details>
<summary><b>🛡️ 안전한 저장과 데이터 관리</b></summary>

- 세이브는 안전하게 저장되고 백업되며, 파일이 손상되면 백업에서 자동으로 복구합니다.
- 구글 계정으로 로그인하면 서버에도 저장되어 웹 버전과 이어집니다. 두 곳에서 따로 키웠으면 어느 쪽을 쓸지 물어봐요.
- 시작할 때 데이터 파일이나 포켓몬 이미지가 없거나 손상되었는지 확인하고, 필요한 항목만 체크된 업데이트 창을 열어 줍니다.
- 웹 버전에 새로 들어온 포켓몬과 모습은 하루에 한 번 확인해서 저절로 받아 옵니다. (포켓몬 이미지를 받아 둔 경우)
</details>

---

## 🛠️ 기술 스택

- **Language**: C#
- **Framework**: WPF (.NET 9)
- **게임 화면**: [웹 버전](https://tamapoke.gomdolit.com/)(Blazor WebAssembly)의 화면 파일을 함께 넣고, 동그란 창 안의 WebView2로 표시
- **Architecture**: MVVM 패턴
- **Data**: JSON ([PokéAPI](https://pokeapi.co/) 기반 게임 데이터, 세이브 파일, 번역 파일)

---

## 🔗 참고 오픈소스 및 원작 리포지토리 (References)

본 데스크톱 프로젝트는 아래의 임베디드/웹 기반 원작 `TamaPoke` 프로젝트들의 게임 루프, 기획 및 아이디어를 참고하여 데스크톱 환경에 맞게 재구성되었습니다:

* [socquique/TamaPoke](https://github.com/socquique/TamaPoke) — 원작 펌웨어 및 기본 다마고치 메커니즘
* [ShadowEnemyx/TamaPoke (Expanded Update)](https://github.com/ShadowEnemyx/TamaPoke/tree/tamapoke-expanded-update) — 확장 기능 및 콘텐츠 레퍼런스
* [DylanPDao/TamaPoke](https://github.com/DylanPDao/TamaPoke) — 배틀 및 추가 시스템 확장 아이디어

---

## 📝 Credits & Acknowledgements

* **Sprite Assets**: 게임 내 사용된 모든 포켓몬 도트 스프라이트(Sprites)는 포켓몬 불가사의 던전 커뮤니티의 오픈소스 프로젝트인 [PMDCollab/SpriteCollab](https://github.com/PMDCollab/SpriteCollab)의 원본 리소스를 활용하였습니다. 고품질의 스프라이트를 제공해 주신 커뮤니티 기여자분들께 깊은 감사를 드립니다.
  * 해당 리소스는 **Creative Commons Attribution-NonCommercial 4.0 International (CC BY-NC 4.0)** 라이선스에 따라 비상업적 목적으로만 사용되었습니다.
  * 라이선스 전문 확인: [https://creativecommons.org/licenses/by-nc/4.0/](https://creativecommons.org/licenses/by-nc/4.0/)
* **Badge Images**: 체육관 배지는 공식 배지 디자인(The Pokémon Company / Nintendo / Game Freak)을 바탕으로 이 프로젝트용으로 만든 32×32 도트 그림입니다.
* **Game Data**: 포켓몬 이름, 종족값, 진화, 기술, 메가진화 데이터는 [PokéAPI](https://pokeapi.co/) ([PokeAPI/api-data](https://github.com/PokeAPI/api-data), BSD-3-Clause)를 바탕으로 만들었습니다. 서바이벌에 쓰는 특성 데이터는 [PokeAPI/pokeapi](https://github.com/PokeAPI/pokeapi)(BSD-3-Clause)를 정리한 것입니다.
* **Survival Moves**: 서바이벌의 대표 기술은 [pkmn/randbats](https://github.com/pkmn/randbats)를 정리했습니다. Copyright (c) 2020-2024 pkmn contributors, MIT License (전문은 `Web/data/survival_moves.LICENSE.txt`)
* **Disclaimer**: 이 프로젝트는 비상업적 팬 프로젝트(Fan Project)이며, 포켓몬스터(Pokémon)와 관련된 모든 저작권 및 상표권은 Nintendo, Creatures Inc., GAME FREAK inc. 에 귀속되어 있습니다.

---

## ⚖️ 라이선스

- **소스 코드**: [MIT](./LICENSE). MIT 라이선스는 소스 코드에만 적용됩니다.
- **이미지와 데이터**: 스프라이트, 체육관 배지, 포켓몬 이름과 데이터는 각 원저작자에게 권리가 있으며(위 Credits 참고) MIT 라이선스 대상이 **아닙니다**. **비상업적 용도로만** 사용할 수 있습니다.
- Pokémon © Nintendo / Creatures Inc. / GAME FREAK inc. 이 프로젝트는 비공식 팬 프로젝트이며, 위 회사들과 관련이 없고 승인을 받지 않았습니다.
