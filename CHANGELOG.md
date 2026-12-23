# Changelog

## [0.4.0](https://github.com/Atypical-Consulting/AdrMcp/compare/v0.3.0...v0.4.0) (2026-12-23)


### Features

* **action:** composite Action that lints ADRs and runs in CI ([#52](https://github.com/Atypical-Consulting/AdrMcp/issues/52)) ([#67](https://github.com/Atypical-Consulting/AdrMcp/issues/67)) ([1c78cab](https://github.com/Atypical-Consulting/AdrMcp/commit/1c78cab4e644765a2655ebd08f534317c7d47821))
* **code-links:** add Roslyn syntax-tree code-link provider ([#55](https://github.com/Atypical-Consulting/AdrMcp/issues/55)) ([#81](https://github.com/Atypical-Consulting/AdrMcp/issues/81)) ([9c88236](https://github.com/Atypical-Consulting/AdrMcp/commit/9c88236f85a594275db2414168983703880b9138))
* **host:** opt-in Streamable HTTP transport ([#48](https://github.com/Atypical-Consulting/AdrMcp/issues/48)) ([#72](https://github.com/Atypical-Consulting/AdrMcp/issues/72)) ([4e3942d](https://github.com/Atypical-Consulting/AdrMcp/commit/4e3942dddf4726b3e4c43eb2d6e09ec44c4f4de9))
* **host:** serve the ADR skills as MCP prompts ([#47](https://github.com/Atypical-Consulting/AdrMcp/issues/47)) ([#75](https://github.com/Atypical-Consulting/AdrMcp/issues/75)) ([e59c2c2](https://github.com/Atypical-Consulting/AdrMcp/commit/e59c2c20ea9390b430aac2cb8fd52b84f1097802))
* **lint:** adr-mcp lint validates an ADR folder without the MCP server ([#51](https://github.com/Atypical-Consulting/AdrMcp/issues/51)) ([#61](https://github.com/Atypical-Consulting/AdrMcp/issues/61)) ([d2e4933](https://github.com/Atypical-Consulting/AdrMcp/commit/d2e4933f0fc59ff4ec85874d064caf44a68d1ee5))
* **services:** link ADRs across scopes as scope/id ([#59](https://github.com/Atypical-Consulting/AdrMcp/issues/59)) ([#74](https://github.com/Atypical-Consulting/AdrMcp/issues/74)) ([0398290](https://github.com/Atypical-Consulting/AdrMcp/commit/0398290c6a55223ae39c5375a9d5087686520de1))
* **services:** scope filters and per-root index across the read surface ([#58](https://github.com/Atypical-Consulting/AdrMcp/issues/58)) ([#71](https://github.com/Atypical-Consulting/AdrMcp/issues/71)) ([6930e10](https://github.com/Atypical-Consulting/AdrMcp/commit/6930e10dfbcbf1a2d5734e80de973da584feb5e9))
* **site:** present the 0.4.0 features on the landing page ([#63](https://github.com/Atypical-Consulting/AdrMcp/issues/63)) ([#83](https://github.com/Atypical-Consulting/AdrMcp/issues/83)) ([3a9a45d](https://github.com/Atypical-Consulting/AdrMcp/commit/3a9a45d4a43e886a78d682584f2cfe3f0a3d450c))
* support multiple ADR roots as scopes ([#57](https://github.com/Atypical-Consulting/AdrMcp/issues/57)) ([#62](https://github.com/Atypical-Consulting/AdrMcp/issues/62)) ([fc000f1](https://github.com/Atypical-Consulting/AdrMcp/commit/fc000f11e48a5397cf864007a373b86c9c91f0d2))
* **templates:** add Y-statement authoring template ([#53](https://github.com/Atypical-Consulting/AdrMcp/issues/53)) ([#60](https://github.com/Atypical-Consulting/AdrMcp/issues/60)) ([6040b05](https://github.com/Atypical-Consulting/AdrMcp/commit/6040b0501e07b0a3366284dd41b662972974665c))
* **templates:** read log4brains-style ADRs and upgrade on first write ([#54](https://github.com/Atypical-Consulting/AdrMcp/issues/54)) ([#65](https://github.com/Atypical-Consulting/AdrMcp/issues/65)) ([20fa9b7](https://github.com/Atypical-Consulting/AdrMcp/commit/20fa9b75d3cb8c81b033dc65455ce87157e4d111))
* **tools:** list every ADR in resources/list ([#76](https://github.com/Atypical-Consulting/AdrMcp/issues/76)) ([#78](https://github.com/Atypical-Consulting/AdrMcp/issues/78)) ([dc3f9df](https://github.com/Atypical-Consulting/AdrMcp/commit/dc3f9dfff5d43948a648aa7f50f06be72b1c7fa8))
* **tools:** serve ADRs, index and graph as MCP resources ([#46](https://github.com/Atypical-Consulting/AdrMcp/issues/46)) ([#73](https://github.com/Atypical-Consulting/AdrMcp/issues/73)) ([3f9fcbe](https://github.com/Atypical-Consulting/AdrMcp/commit/3f9fcbe90a4bf8324a22d8aaeeba098688a39ab2))


### Bug Fixes

* **host:** harden the HTTP transport ([#77](https://github.com/Atypical-Consulting/AdrMcp/issues/77)) ([#80](https://github.com/Atypical-Consulting/AdrMcp/issues/80)) ([eb5f0a5](https://github.com/Atypical-Consulting/AdrMcp/commit/eb5f0a545ebbe76e54ae7fc2c40819e1e70cd821))
* **templates:** tolerate decorated legacy status bullets ([#69](https://github.com/Atypical-Consulting/AdrMcp/issues/69)) ([#70](https://github.com/Atypical-Consulting/AdrMcp/issues/70)) ([6f5e245](https://github.com/Atypical-Consulting/AdrMcp/commit/6f5e2451199f750c378cce76c978d2ec6e12c809))
* **templates:** unique synthetic ids for date-prefixed log4brains files ([#68](https://github.com/Atypical-Consulting/AdrMcp/issues/68)) ([#79](https://github.com/Atypical-Consulting/AdrMcp/issues/79)) ([be12484](https://github.com/Atypical-Consulting/AdrMcp/commit/be124844a76c0340c8d7e633da7d9d092b2294b2))

## [0.3.0](https://github.com/Atypical-Consulting/AdrMcp/compare/v0.2.1...v0.3.0) (2026-12-23)


### ⚠ BREAKING CHANGES

* the AdrMcp dotnet tool, dnx and the .mcpb bundle now need .NET 11 instead of .NET 10. The Docker image carries its own runtime.

### Build System

* target .NET 11 ([#40](https://github.com/Atypical-Consulting/AdrMcp/issues/40)) ([340dac6](https://github.com/Atypical-Consulting/AdrMcp/commit/340dac67bae3c95893227dc0aaad40de03445ad8))

## [0.2.1](https://github.com/Atypical-Consulting/AdrMcp/compare/v0.2.0...v0.2.1) (2026-07-09)


### Bug Fixes

* shorten MCP Registry description under the 100-char limit ([#11](https://github.com/Atypical-Consulting/AdrMcp/issues/11)) ([1561598](https://github.com/Atypical-Consulting/AdrMcp/commit/1561598915b010427125168fa84be1b13362a4b0))

## [0.2.0](https://github.com/Atypical-Consulting/AdrMcp/compare/v0.1.0...v0.2.0) (2026-07-09)


### Features

* read frontmatter-less classic Nygard ADRs by filename convention ([#8](https://github.com/Atypical-Consulting/AdrMcp/issues/8)) ([f8bd0f7](https://github.com/Atypical-Consulting/AdrMcp/commit/f8bd0f7a3333477a407cb7adf2e07320a17ed115))

## 0.1.0 (2026-07-08)


### Features

* AdrMcp MCP server for Architectural Decision Records ([beed087](https://github.com/Atypical-Consulting/AdrMcp/commit/beed087d8111b2bbef05d846398f612b96f9f61c))
* Claude skills for authoring, reviewing, and superseding ADRs ([e64e330](https://github.com/Atypical-Consulting/AdrMcp/commit/e64e330cb9adffe2fcc32b65318e8bb3e6cb6798))
* GitHub Pages landing site ([1b07181](https://github.com/Atypical-Consulting/AdrMcp/commit/1b0718115f323d75c019a299f54503a20853d2bf))
* MCP distribution — registry manifest, MCPB bundle, and packaging ([cc17f46](https://github.com/Atypical-Consulting/AdrMcp/commit/cc17f46f3b48d38c30dd0a949b7eeb779a77d74a))


### Miscellaneous Chores

* set initial release version to 0.1.0 ([16794c2](https://github.com/Atypical-Consulting/AdrMcp/commit/16794c232abb1b1756f08f584ed2727d803895b1))
