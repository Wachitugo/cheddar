# Política de seguridad

## Versiones con soporte

Solo la última versión publicada en [Releases](https://github.com/Wachitugo/cheddar/releases) recibe correcciones.

## Reportar una vulnerabilidad

Si encuentras un problema de seguridad, **no abras un issue público**. Usa
[*Report a vulnerability*](https://github.com/Wachitugo/cheddar/security/advisories/new)
en la pestaña **Security** del repositorio (aviso privado de GitHub). Responderemos lo antes posible.

## Alcance

Cheddar se comunica con dispositivos USB/Bluetooth mediante IOKit HID:

- No requiere permisos de administrador ni instala extensiones del kernel o drivers.
- No abre las colecciones de teclado y no necesita el permiso de *Monitoreo de entrada*.
- Solo se conecta a `api.github.com` para buscar actualizaciones (una vez al día; se puede desactivar en Preferencias). No envía datos tuyos ni de tu mouse. Los demás enlaces abren GitHub en tu navegador cuando haces clic.
- Los drivers son **de solo lectura**: envían consultas de estado y nunca escriben la configuración del mouse.

Son de especial interés los reportes sobre drivers que envíen comandos inesperados a un dispositivo.
