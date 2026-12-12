# Follow My Line

> "작은 낙서 속 친구 두두와 함께 탈출하자!"

**2인 온라인 협동 퍼즐 플랫포머 · Windows PC**
Team 유공 · 게임제작 프로젝트 II

한 사람은 3D 방 안의 **하루**가 되어 벽에 크레파스로 선을 긋고, 다른 한 사람은 벽 속 2D 세계의 **두두**가 되어 그 선을 밟고 걷는다. 두 사람은 서로 다른 화면을 보면서 말로 소통해야 함께 탈출할 수 있다.

<!-- ⚠️ 대표 스크린샷 1장: docs/images/ 에 넣고 아래 줄의 주석을 풀 것 -->
<!-- ![Follow My Line](docs/images/screenshot.png) -->

## 목차

1. [게임 목표](#게임-목표)
2. [실행 방법](#실행-방법)
3. [조작법](#조작법)
4. [AI 소개](#ai-소개)
5. [팀원 역할](#팀원-역할)
6. [영상 링크](#영상-링크)
7. [문서](#문서)

## 게임 목표

1. **하루**(3D)가 벽에 선을 그려 길을 만든다.
2. **두두**(2D)가 그 선을 발판 삼아 걷고 점프한다.
3. 번개 구름, 지우개, 바람, 안개 같은 장애물을 피한다.
4. 스테이지의 **별을 모두 모으면 문이 열린다.** 두 사람이 모은 별은 함께 센다.
5. 두두가 문으로 들어가면 클리어다.

진행 순서는 **튜토리얼 → 스테이지 1 → 최종 클리어**다. 전시에서는 한 팀이 클리어하는 데 10~20분 정도 걸렸다. 클리어하면 함께한 시간이 나오고, 랭킹에 팀 이름을 남길 수 있다.

두두가 떨어지거나 장애물에 당하면 마지막 체크포인트에서 다시 시작한다.

## 실행 방법

### 준비물

- Windows 10/11 64비트 PC **두 대** (한 대는 하루, 한 대는 두두)
- 두 PC가 **인터넷에 연결**되어 있거나, **같은 네트워크**(같은 공유기 또는 LAN 케이블)에 있어야 한다.
- 마이크는 없어도 된다. 있으면 게임 안에서 음성 채팅을 쓸 수 있다.

### 실행

1. [GitHub Release v1.0](https://github.com/dawon112/DrawAndGo/releases/tag/v1.0)에서 `FollowMyLine_v1.0_Windows.zip`을 내려받아 두 PC에서 각각 압축 해제한다.
2. 폴더 안의 `DrawAndGo.exe`를 실행한다.
   - "Windows의 PC 보호" 창이 뜨면 **추가 정보 → 실행**을 누른다.
   - 방화벽 허용 창이 뜨면 **허용**을 누른다. 허용하지 않으면 LAN으로 연결할 수 없다.
3. **하루 PC:** 타이틀에서 시작 → **방 만들기**를 누르면 방 코드가 나온다. 방을 만든 사람이 하루가 된다.
4. **두두 PC:** 시작 → **참가하기**를 누르고 하루 화면의 코드를 입력한다.
5. 두 사람이 모두 들어오면 튜토리얼이 시작된다.

### 인터넷이 없을 때 (LAN 모드)

- 인터넷이 없으면 방을 만든 지 6초 뒤에 자동으로 **LAN 방**이 열린다. LAN 방의 코드는 4자리다.
- 처음부터 LAN으로 하려면, `DrawAndGo.exe`와 같은 폴더에 빈 `lan.txt` 파일을 만들거나 `-lan` 옵션을 붙여 실행한다.
- LAN 모드는 UDP 포트 7787과 47787을 쓴다. 연결이 안 되면 두 PC가 같은 네트워크에 있는지, 방화벽에서 막지 않았는지 확인한다.

### 소스에서 열기

- Unity **6000.5.6f1**로 이 저장소를 연다.
- 빌드 씬 순서: `TitleScene` → `Tutorial` → `Player3DScene`(스테이지 1)

## 조작법

### 하루 (3D, 방을 만든 PC)

| 키 | 동작 |
|---|---|
| W A S D | 이동 |
| 마우스 | 시점 회전 (화면 가운데에 조준점) |
| 마우스 왼쪽 버튼 (누른 채 움직이기) | 벽에 크레파스로 선 그리기 |
| E | 크레파스 ↔ 지우개 바꾸기 |
| Space | 점프 |
| Shift | 달리기 |

### 두두 (2D, 참가한 PC)

| 키 | 동작 |
|---|---|
| A D | 좌우 이동 |
| Space | 점프 |

### 두 사람 공통

| 키 | 동작 |
|---|---|
| Enter | 튜토리얼 대사 넘기기 |
| C | 퀵채팅 창 열기·닫기 |
| 1 ~ 9 | 퀵채팅 보내기 ("이쪽이야!", "여기에 그려줘!" 등) |
| V | 마이크 켜기·끄기 |
| K | 튜토리얼 건너뛰기 투표 (두 사람 모두 동의해야 건너뜀) |
| R | 스테이지 다시 시작 투표 (두 사람 모두 동의해야 다시 시작) |
| Q | 스테이지 시작 카메라 연출 건너뛰기 |
| Esc | 설정 메뉴 (상대방 게임은 멈추지 않는다) |

조작 키, 마우스 감도, 음량, 해상도, 화면 모드, 밝기는 **설정**에서 바꿀 수 있다.

**전시 운영자용:** 타이틀의 랭킹 화면에서 `Ctrl + Shift + Backspace`를 3초 동안 누르면 랭킹 기록이 초기화된다.

## AI 소개

이 게임은 **개발 과정에서 생성형 AI를 활용**해 만들었다. 게임 안에서 AI가 돌아가지는 않는다. 플레이 중에 AI 서비스에 접속하지 않고, API 키도 쓰지 않는다.

| 도구 | 쓴 곳 |
|---|---|
| **Claude Code** (Claude Opus 5.5) + Unity MCP | 인게임 기능 프로그래밍, Unity 에디터 작업 자동화, 코드로 만든 그림·소리, 홍보영상 제작 코드. 전시 버전(12/4)까지 커밋 111개 중 50개에 `Co-Authored-By: Claude` 표기 |
| Codex | 인게임 기능 프로그래밍 보조 (커밋에 표기가 남지 않음) |
| ChatGPT | 게임 기획, 타이틀 일러스트 이미지 초안 |
| Tripo | 하루 3D 모델 생성, 자동 리깅 (손가락 제외) |
| Suno | 배경음악 3곡 (타이틀, 인게임, 클리어) |

**AI로 만든 결과물 표기**

- **코드:** 세 명 모두 Codex와 Claude Code의 보조를 받았다. 초기 프로토타입은 직접 짰고, 이후 네트워크 동기화, 튜토리얼 진행, 연출·피드백, UI, 스테이지 제작 도구, LAN 모드, 최적화를 AI와 함께 만들었다.
- **그림:** 타이틀 하루 일러스트는 직접 그린 초안 → ChatGPT 이미지 생성 → 직접 리터칭 → 직접 레이어 분리·Spine 애니메이션 순서로 만들었다. HUD 그림 10종 (`Assets/Resources/UI/Hud/`), 장애물 피드백 그림, 별 장벽, 바닥 나무판 텍스처, Stage 1 소품은 Claude Code가 짠 코드가 그렸다.
- **3D 모델:** 하루 모델은 Tripo로 생성하고 자동 리깅했다. 자동 리깅에 손가락이 포함되지 않아, 손가락 리깅은 Blender에서 직접 했다.
- **소리:** 배경음악 3곡은 Suno로 만들었다. 크레파스·지우개 소리 9종, 장애물 효과음 30종, 홍보영상 효과음 6종은 Claude Code가 짠 코드가 합성했다.
- **영상:** 전시 홍보영상은 Claude Code가 짠 코드로 편집했다. 게임 화면은 직접 녹화했다 (`PromoVideo/`).
- **문서:** 제출 문서(README, `docs/`)의 초안은 Claude Code가 git 기록과 기획서를 대조해 썼고, 황유선이 확인하고 고쳤다.

**AI 없이 직접 만든 것:** 두두 스프라이트, 장애물·별 그림, UI 아이콘, 타이틀 로고, 크레파스·지우개 3D 모델(Blender 모델링), 하루 손가락 리깅(Blender) (황유선)

팀은 콘셉트와 규칙, 장애물 기믹 콘셉트, 초기 프로토타입, 네트워크 설계 원칙, 레벨 설계도, 테스트와 밸런스 판단을 직접 했다. AI가 고친 코드가 새 버그를 만들었다가 테스트에서 잡힌 사례 등 자세한 내용은 **[docs/ai-usage.md](docs/ai-usage.md)**에 있다.

## 팀원 역할

팀원 3명 중 김다원, 김설미는 다른 학과·학교 학생으로 함께 참여했다.

| 이름 | GitHub | 역할 | 주요 작업 |
|---|---|---|---|
| 황유선 | [@yusun1115](https://github.com/yusun1115) | 팀장 · 기획 · 그래픽 · 통합 | 기획서·개발 일정, 두두·장애물·UI 그림, 타이틀 일러스트·Spine, 네트워크 동기화와 튜토리얼 통합, 연출·UI, Stage 1 레벨 디자인, LAN 모드, 전시 운영 |
| 김다원 | [@JuMukbab](https://github.com/JuMukbab) | 프로그래머 A (Stage · 기믹 · Tutorial) | 2D·3D 세계와 시점 전환, 크레파스 그리기 물리, 장애물(No Draw·바람·지우개·자석·용암), 튜토리얼 시스템과 맵 |
| 김설미 | [@snowmi0306](https://github.com/snowmi0306) | 프로그래머 B (Network · Session · UI) | 타이틀·방 만들기 UI, 2인 접속, 설정(화면·소리·조작), 리스폰, 튜토리얼 구역 잠금 |

## 영상 링크

| 영상 | 링크 |
|---|---|
| 홍보영상 | [Google Drive](https://drive.google.com/file/d/19fMdOesdNL_6qphbWTTz0E6z7kjGQwaF/view?usp=sharing) |
| 플레이 영상 (두두 시점) | [Google Drive](https://drive.google.com/file/d/1b6cTvTdKbWMrmgDx9bG19KZLDkLfLvTK/view?usp=sharing) |
| 플레이 영상 (하루 시점) | [Google Drive](https://drive.google.com/file/d/1sghHBoivcNmL3GWwnDBupPQ28xkS6YsE/view?usp=sharing) |
| 프로토타입 영상 (중간 발표) | [Google Drive](https://drive.google.com/file/d/1evDLb9fKnrU4rCIRE3rMSEjaAQ7exEo9/view?usp=sharing) |

## 문서

- [기획 대비 달성도 보고서](docs/achievement-report.md)
- [생성형 AI 사용 정리](docs/ai-usage.md)
- [팀 포스트모템](docs/postmortem.md)

## 사용한 에셋과 라이선스

- [Stylized Wood Textures](https://assetstore.unity.com/packages/2d/textures-materials/wood/stylized-wood-textures-213607), [Free Wood Door Pack](https://assetstore.unity.com/packages/3d/props/interior/free-wood-door-pack-280509) (Unity Asset Store)
- 하루 애니메이션 원본: Mixamo
- 타이틀 애니메이션: Spine Runtime 4.2 (`Packages/com.esotericsoftware.spine.spine-unity`)
- 폰트: 학교안심 나들이
- 엔진: Unity 6000.5.6f1, Netcode for GameObjects, Unity Multiplayer Services (Relay)
