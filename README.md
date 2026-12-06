# Asset Name Copy

Cities: Skylines II mod. In the editor's **Import asset** tool, the **Existing prefab** preset now copies the template's shown name and description (all languages it has) to the new asset, and names a new prefab `<template>_copy`.

에디터 에셋 가져오기에서 **기존 프리패브** 사전 설정을 쓰면 템플릿의 표시 이름과 설명을 새 에셋에 복사하고, 새 프리패브 이름을 `<템플릿>_copy`로 정합니다.

- Paradox Mods: id 170966
- Uses Harmony **2.2.2** (bundled). 2.3.x makes the game's Burst post-processor fail on `0Harmony.dll`.
- `ImportAssets` is overloaded in the game; the patch targets the public static one.
- Log: `Logs/AssetNameCopy.log`
