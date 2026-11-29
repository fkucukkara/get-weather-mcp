# Security Policy

## Reporting a vulnerability

Do not open a public issue. Use GitHub's private vulnerability reporting
(**Security > Report a vulnerability**) on this repository. Include reproduction steps and the
affected version or commit. You can expect an acknowledgement within a few business days.

## Supported versions

This is a proof of concept. Only the `main` branch receives security fixes.

## Security design notes

- No secrets are committed. The OpenWeatherMap API key comes from user-secrets locally and from Key Vault in Azure.
- The MCP endpoint requires a Microsoft Entra access token carrying the `Mcp.Invoke` app role. See [docs/architecture.md](docs/architecture.md).
- `Auth:Enabled=false` is intended for local development only; the server logs a warning when it is set.
- If a key is exposed, rotate it at the provider and update the Key Vault secret.
