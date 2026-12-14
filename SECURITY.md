# Reporting a security issue

Please use [private vulnerability reporting](https://github.com/JasperSoosaar25/Mosslight/security/advisories/new) for issues that could compromise a PC, account or save file. Include the release version, operating system, impact and a minimal reproduction with dummy data. Do not send access tokens or account files.

## Trust boundaries

- Mosslight uses the [Prism command line](https://prismlauncher.org/wiki/getting-started/command-line-interface/) for Microsoft account selection and game launch. Choose only a trusted Prism executable.
- Mods and modpacks can execute third-party code. A SHA-512 match confirms that a download matches the file described by Modrinth. It cannot establish that the project is safe.
- Local Minecraft logs may contain chat, server addresses, player names and private paths. Review and redact them manually before posting a report.
- Backups are local ZIP archives. Keep independent copies of important worlds on another device. Avoid editing a world from more than one tool at once.
- Public preview ZIPs are unsigned. Download from this repository's releases and compare the SHA-256 digest before running.
