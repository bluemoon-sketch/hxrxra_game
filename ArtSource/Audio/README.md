# 해월병원 정문과 호로라 전투 효과음

게임에는 `Assets/Game/Resources/Foley`의 48 kHz 모노 PCM WAV 25개를 사용한다. 원본 녹음은 속도와 음역을 조정해 겹치고, 공간의 초기 반사와 잔향을 더해 편집했다.

## 미리듣기

- `Entrance.wav`는 정문을 처음 열 때 쓰는 전용 소리다. 손이 닿는 시점부터 재생하며 0.21초 뒤 문이 밀리기 시작한다.
- `Horora-Combo.wav`는 배경음을 뺀 편집본이다. 헛스윙 두 번, 맨손 2연타, 빠루 3연타, 절단기 3연타, 벽에 부딪히는 맨손과 도구 순으로 들을 수 있다.

## 재생 방식

첫 입장 연출은 `HospitalTour.Enter`에서 처리한다. 다른 문과 보관함은 기존 소리를 유지한다.
`StrikeAudio`는 휘두르는 소리와 충돌 소리를 별도로 재생한다. 각 소리는 A와 B가 번갈아 나오며, 헛스윙은 충돌음 순서에 영향을 주지 않는다. 빠루와 절단기의 마지막 내려치기는 Heavy를 공유한다.

## 원본 녹음

아래 자료는 제작자가 각 배포 페이지에서 [CC0](https://creativecommons.org/publicdomain/zero/1.0/)로 제공했다.

| 녹음 | 제작자 | 사용한 부분 |
| --- | --- | --- |
| [100 CC0 metal and wood SFX](https://opengameart.org/content/100-cc0-metal-and-wood-sfx) | rubberduck | 손잡이, 금속 프레임, 도구의 떨림과 충돌 |
| [Various Sound Effects](https://opengameart.org/content/various-sound-effects) | laleksic | 걸쇠, 경첩, 마찰 |
| [Old elevator door](https://opengameart.org/content/old-elevator-door) | sinny | 문이 밀리고 멈추는 저음 |
| [Swishes Sound Pack](https://opengameart.org/content/swishes-sound-pack) | artisticdude | 공기를 가르는 소리 |
| [Thwack Sounds](https://opengameart.org/content/thwack-sounds) | Jordan Irwin (AntumDeluge) | 둔탁한 충격과 짧은 파열음 |
| [40 wet towel club/pound/hit/attack sounds](https://opengameart.org/content/40-wet-towel-clubpoundhitattack-sounds) | qubodup | 적에게 닿는 타격음 |
