APP      := build/Cheddar.app
VERSION  := $(shell /usr/libexec/PlistBuddy -c "Print CFBundleShortVersionString" Resources/Info.plist)
ZIP      := dist/Cheddar-macOS.zip
DMG      := dist/Cheddar.dmg
INSTALL  := /Applications/Cheddar.app

.PHONY: build test run install uninstall clean dist dmg release release-local icon previews

build: ## Compila build/Cheddar.app (universal arm64 + x86_64)
	@./scripts/build.sh

test: ## Run driver tests and the localization check
	@./scripts/test.sh
	@./scripts/check-localization.sh

run: build ## Compila y abre la app
	@pkill -x Cheddar || true
	@open $(APP)

install: build ## Copia la app a /Applications
	@pkill -x Cheddar || true
	@# Reemplaza el contenido sin borrar el bundle: si se borra, el Dock descarta el ícono fijado.
	@mkdir -p "$(INSTALL)"
	@rsync -a --delete $(APP)/ "$(INSTALL)/"
	@echo "✓ Instalada en $(INSTALL)"
	@open "$(INSTALL)"

uninstall: ## Quita la app de /Applications y sus preferencias
	@pkill -x Cheddar || true
	@rm -rf "$(INSTALL)"
	@defaults delete io.github.wachitugo.cheddar 2>/dev/null || true
	@echo "✓ Desinstalada"

dmg: build ## Genera dist/Cheddar.dmg (arrastrar a Aplicaciones)
	@./scripts/make-dmg.sh

release: dist dmg ## Genera el zip y el DMG con nombres estables para Releases

release-local: ## Plan B: compila el tag en este Mac y sube el DMG y el zip a su release (TAG=vX.Y.Z, ARGS=--dry-run)
	@./scripts/release-local.sh $(TAG) $(ARGS)

dist: build ## Genera dist/Cheddar-macOS.zip para publicar en Releases
	@mkdir -p dist
	@rm -f $(ZIP)
	@./scripts/sign.sh $(APP) >/dev/null
	@ditto -c -k --sequesterRsrc --keepParent $(APP) $(ZIP)
	@echo "✓ $(ZIP)"

icon: ## Regenera Resources/AppIcon.icns
	@./scripts/make-icon.sh

previews: ## Regenera las imágenes de docs/images
	@./scripts/render-previews.sh

clean: ## Borra build/ y dist/
	@rm -rf build dist
