# Third-Party Software Notices & Acknowledgments

**Afterlight for Windows** (`v1.0.0`) incorporates or interacts with the following open-source libraries and documented public services. All bundled demo lyrics, vector maps, icons, procedural artwork, and ambient demo audio are 100% original works generated at runtime.

---

## 1. .NET Runtime, Base Class Libraries & WPF (`Microsoft.NETCore.App` / `Microsoft.WindowsDesktop.App`)
- **Copyright:** Copyright (c) .NET Foundation and Contributors
- **License:** MIT License
- **Repository:** https://github.com/dotnet/runtime · https://github.com/dotnet/wpf

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.

---

## 2. Vortice.Windows & SharpGen Runtime (`Vortice.Direct3D11`, `Vortice.Direct2D1`, `Vortice.DirectWrite`, `Vortice.DXGI`, `Vortice.DirectComposition`, `Vortice.MediaFoundation`)
- **Version:** 3.8.3
- **Copyright:** Copyright (c) Amer Koleci and Contributors
- **License:** MIT License
- **Repository:** https://github.com/amerkoleci/Vortice.Windows

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.

---

## 3. LRCLIB Public Synced Lyrics Service
- **Documentation:** https://lrclib.net/docs
- **Usage Scope:** Queried live on user machines over HTTPS (`GET /api/get` and `GET /api/search`) with a descriptive `User-Agent` header (`Afterlight/1.0.0`), local rate-limit backoff, and a user-accessible **Clear cache** action. Zero commercial lyrics are bundled inside the Afterlight distribution.

---

## 4. Typography Notes
Afterlight resolves installed Windows system typefaces at runtime (`Segoe UI Variable`, `Segoe UI`, `Bahnschrift`, `Georgia` / `Sitka Text`, `Arial`, `Calibri` / `Candara`, `Trebuchet MS`, `Constantia` / `Palatino Linotype`, and `Consolas` for monospace code scenes) without redistributing proprietary font files.


---

## Bundled Typography (SIL Open Font License 1.1)

The following open-licensed font families are bundled under `Assets/Fonts/` for deterministic cross-machine rendering under the **SIL Open Font License, Version 1.1**:

- **Inter** (`Inter[opsz,wght].ttf`) — Rasmus Andersson (OFL-1.1)
- **Inter Tight** (`InterTight[wght].ttf`) — Rasmus Andersson (OFL-1.1)
- **Anton** (`Anton-Regular.ttf`) — Vernon Adams (OFL-1.1)
- **Bebas Neue** (`BebasNeue-Regular.ttf`) — Ryoichi Tsunekawa / Dharma Type (OFL-1.1)
- **Playfair Display** (`PlayfairDisplay-Italic[wght].ttf`) — Claus Eggers Sørensen (OFL-1.1)
- **DM Serif Display** (`DMSerifDisplay-Regular.ttf`) — Colophon Foundry (OFL-1.1)
- **Instrument Serif** (`InstrumentSerif-Regular.ttf`, `InstrumentSerif-Italic.ttf`) — Instrument (OFL-1.1)
- **Fraunces** (`Fraunces-Italic[SOFT,WONK,opsz,wght].ttf`) — Undercase Type (OFL-1.1)
- **Space Grotesk** (`SpaceGrotesk[wght].ttf`) — Florian Karsten (OFL-1.1)
- **Syne** (`Syne[wght].ttf`) — Bonjour Monde (OFL-1.1)
- **Unbounded** (`Unbounded[wght].ttf`) — Studio Koto / Polkadot (OFL-1.1)
- **Bricolage Grotesque** (`BricolageGrotesque[opsz,wdth,wght].ttf`) — Mathieu Triay (OFL-1.1)
- **JetBrains Mono** (`JetBrainsMono[wght].ttf`) — JetBrains (OFL-1.1)
- **Nunito** (`Nunito[wght].ttf`) — Vernon Adams / Cyreal (OFL-1.1)


---

## Bundled 3D Emoji Artwork (MIT License)

- **Microsoft Fluent UI Emoji (3D PNGs)** (`Assets/FluentEmoji3D/*.png`) — Copyright (c) Microsoft Corporation, licensed under the **MIT License** (`https://github.com/microsoft/fluentui-emoji`).
