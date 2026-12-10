APP      := build/Cheddar.app
VERSION  := $(shell /usr/libexec/PlistBuddy -c "Print CFBundleShortVersionString" Resources/Info.plist)
ZIP      := dist/Cheddar-$(VERSION).zip
INSTALL  := /Applications/Cheddar.app

.PHONY: build test run install uninstall clean dist icon previews

build: ## Compila build/Cheddar.app (universal arm64 + x86_64)
	@./scripts/build.sh

test: ## Ejecuta las pruebas de los drivers
	@./scripts/test.sh

run: build ## Compila y abre la app
	@pkill -x Cheddar || true
	@open $(APP)

install: build ## Copia la app a /Applications
	@pkill -x Cheddar || true
	@rm -rf "$(INSTALL)"
	@ditto $(APP) "$(INSTALL)"
	@echo "✓ Instalada en $(INSTALL)"
	@open "$(INSTALL)"

uninstall: ## Quita la app de /Applications y sus preferencias
	@pkill -x Cheddar || true
	@rm -rf "$(INSTALL)"
	@defaults delete io.github.wachitugo.cheddar 2>/dev/null || true
	@echo "✓ Desinstalada"

dist: build ## Genera el zip para publicar en Releases
	@mkdir -p dist
	@rm -f $(ZIP)
	@ditto -c -k --sequesterRsrc --keepParent $(APP) $(ZIP)
	@echo "✓ $(ZIP)"

icon: ## Regenera Resources/AppIcon.icns
	@./scripts/make-icon.sh

previews: ## Regenera las imágenes de docs/images
	@./scripts/render-previews.sh

clean: ## Borra build/ y dist/
	@rm -rf build dist
