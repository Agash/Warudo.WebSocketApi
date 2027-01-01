# Changelog

## Unreleased

### Added

- **Allow other computers** in the plugin's settings, for Warudo on another computer. It is off unless turned on, and the
  plugin then listens on every IPv4 address.
- Five wrong pairing tokens make an address wait for a minute. The plugin answers `tooManyAttempts` (-32003) meanwhile,
  `WarudoErrorCode.TooManyAttempts` in the client.
- `WarudoException.PluginProtocol` and `WarudoClient.ProtocolVersion` tell whether the plugin or the client is the older
  one when they speak different versions of the protocol.

### Fixed

- A text that looks like a date keeps its form. The plugin used to read `2024-01-02T03:04:05Z` as a date and to pass it on
  written another way, in requests, in values of data inputs, and in copies of assets and blueprints.
- A message that is not text is answered with an error.
- A parameter of another JSON type is refused. The plugin used to take `"1"` for a number, `5` for a text and `1.5` for a
  whole number.
