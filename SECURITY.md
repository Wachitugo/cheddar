# Security policy

> 🇪🇸 **En español:** si encuentras un problema de seguridad, **no abras un issue público**: repórtalo en privado con [*Report a vulnerability*](https://github.com/Wachitugo/cheddar/security/advisories/new) (pestaña **Security** del repositorio). Puedes escribir en español. Solo la última versión publicada recibe correcciones.

## Supported versions

Only the latest version published in [Releases](https://github.com/Wachitugo/cheddar/releases) receives fixes.

## Reporting a vulnerability

If you find a security issue, **don't open a public issue**. Use
[*Report a vulnerability*](https://github.com/Wachitugo/cheddar/security/advisories/new)
in the repository's **Security** tab (a private GitHub advisory). We'll answer as soon as possible. Reports in English, Spanish or Portuguese are welcome.

## Scope

Cheddar talks to USB/Bluetooth devices through IOKit HID (macOS) and the HID APIs of Windows (beta):

- It doesn't require administrator rights and doesn't install kernel extensions or drivers.
- Reading the battery doesn't open keyboard collections and doesn't need the *Input Monitoring* permission.
- The optional measurements (DPI and polling rate) read raw mouse movement with *Input Monitoring* only while measuring. The optional button and scroll settings use *Accessibility* (a `CGEventTap`) and only intercept extra mouse buttons and the scroll wheel, never the keyboard.
- It only connects to `api.github.com` to check for updates (once a day; it can be turned off in Preferences). It never sends data about you or your mouse. Other links open GitHub in your browser when you click them.
- Drivers are **read-only**: they send status queries and never write the mouse's configuration.
- Releases are signed with a self-signed certificate ("Cheddar Self-Signed") or ad-hoc; they are not notarized by Apple. Build from source if you want to verify the binary yourself.

Reports about drivers that send unexpected commands to a device, or about the event tap intercepting more than it should, are especially welcome.
