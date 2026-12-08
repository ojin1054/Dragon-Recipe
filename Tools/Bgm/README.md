# 배경음악 직접 작곡 (R-386)

ElevenLabs 음악 기능이 유료 플랜 전용이라, 음을 코드로 적어 합성한다. 필요한 것은 Python과 numpy뿐이다.

```powershell
python Tools/Bgm/songs.py <출력 폴더>          # 세 곡 모두
python Tools/Bgm/songs.py <출력 폴더> nest     # 한 곡만 (nest · flight · war)
```

- `synth.py`: 악기(기타·하프·플루트·호른·현악·셀레스타·북 등)를 배음 합성으로 만들고, 리버브를 걸고, 곡 끝에서 넘친 울림을 앞에 더해 끊김 없이 반복되게 한다.
- `songs.py`: 장면별 곡. 코드 진행은 `prog`, 선율은 마디마다 `(박, 길이, MIDI 음)` 목록이다. 악기 크기는 `note(..., gain)`으로 정한다.
  - 둥지: F장조, 75 BPM, 16마디
  - 비행: D장조, 110 BPM, 32마디
  - 전투: D단조, 140 BPM, 32마디
- `songs2.py`: 비행·전투 다시 뽑기(비행 B 켈틱 6/8, 비행 C 영화풍, 전투 B 3+3+2 질주, 전투 C 묵직한 대작풍). `python Tools/Bgm/songs2.py <출력 폴더> [flight_b flight_c war_b war_c]`
- 결과 wav(44.1 kHz 스테레오)는 "드래곤 효과음 시안" 페이지의 배경음악 칸에서 듣는다. 고른 뒤 게임에 넣는다.
- `songs3.py` (R-388): 둥지·비행 B·전투 B의 따뜻한 편곡. 높은 순음 선율(휘슬·셀레스타·높은 옥타브 피들)을 빼고 현악 합주·첼로·클라리넷·펠트 피아노로 다시 짜고, `render(warm=True)`로 믹스의 고음을 누른다. `python Tools/Bgm/songs3.py <출력 폴더> [nest flight war]`
- 새 곡을 짤 때는 `synth.py` 아래쪽 "따뜻한 음색" 악기(`strings_sec`, `cello`, `clarinet`, `alto_flute`, `felt_piano`, `nylon` 등)를 쓴다. 위쪽의 `whistle`·`bell`·`musicbox`처럼 순음에 가까운 악기를 높은 음역 선율에 쓰면 칩튠처럼 들린다.
- `songs4.py` (R-389): 비행·전투를 잔잔한 바탕 음악으로 새로 작곡. 음을 적게 쓴다(화음은 길게, 선율은 긴 음 몇 개, 북은 마디 첫 박 정도). `python Tools/Bgm/songs4.py <출력 폴더> [flight war]`
- `songs5.py` (R-390): 월드 곡(비행·전투 공용, 게임에 들어간 `bgm_world.wav`). 잔잔하지만 화음이 마디마다 바뀌고 2박보다 긴 음이 없다. `python Tools/Bgm/songs5.py <출력 폴더>`
