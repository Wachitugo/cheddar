## Qué cambia
<!-- Resumen breve del cambio y por qué. Enlaza el issue: "Closes #123". -->

## Tipo de cambio
- [ ] 🐞 Corrección de bug
- [ ] 🖱️ Driver nuevo o soporte para un mouse
- [ ] ✨ Mejora de la app
- [ ] 📝 Documentación / traducción

## Cómo se probó
- [ ] `make build` sin errores ni warnings
- [ ] `make test` pasa
- [ ] Probado en hardware real — modelo: <!-- marca, modelo, VID:PID -->
- [ ] Salida de `--print` incluida abajo

<details><summary>Salida de <code>--print</code></summary>

```
pega aquí
```
</details>

## Checklist
- [ ] El código sigue las Swift API Design Guidelines y no agrega dependencias externas
- [ ] Los commits siguen Conventional Commits
- [ ] Actualicé la documentación (README, CHANGELOG, docs/) si aplica
- [ ] **Si el driver escribe configuración al mouse** (DPI, polling, botones…): incluí la captura del driver oficial, lo probé en hardware real y documenté cómo respaldar/restaurar la configuración
