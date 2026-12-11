<!-- English or Spanish are both fine. / Puedes escribir en inglés o en español. -->

## What changes / Qué cambia
<!-- Short summary of the change and why. Link the issue: "Closes #123". -->

## Type of change / Tipo de cambio
- [ ] 🐞 Bug fix / Corrección de bug
- [ ] 🖱️ New driver or mouse support / Driver nuevo o soporte para un mouse
- [ ] ✨ App improvement / Mejora de la app
- [ ] 📝 Documentation / translation — Documentación / traducción

## How it was tested / Cómo se probó
- [ ] `make build` without errors or warnings / sin errores ni warnings
- [ ] `make test` passes (drivers + localization) / pasa (drivers + traducciones)
- [ ] `scripts/check-links.sh` passes (if docs changed) / pasa (si cambió la documentación)
- [ ] Tested on real hardware / Probado en hardware real — model / modelo: <!-- brand, model, VID:PID -->
- [ ] `--print` output included below / Salida de `--print` incluida abajo

<details><summary><code>--print</code> output / salida</summary>

```
paste here / pega aquí
```
</details>

## Checklist
- [ ] Follows the Swift API Design Guidelines and adds no external dependencies / Sigue las Swift API Design Guidelines y no agrega dependencias externas
- [ ] Commits follow Conventional Commits / Los commits siguen Conventional Commits
- [ ] UI texts use `L("…")` and exist in every `Localizable.strings` / Los textos de UI usan `L("…")` y están en todos los `Localizable.strings`
- [ ] Docs updated (README and translations, CHANGELOG, docs/) if applicable / Actualicé la documentación si aplica
- [ ] **If the driver writes configuration to the mouse** (DPI, polling, buttons…): I included the official driver capture, tested it on real hardware and documented how to back up/restore the configuration / **Si el driver escribe configuración al mouse**: incluí la captura del driver oficial, lo probé en hardware real y documenté cómo respaldar/restaurar la configuración
