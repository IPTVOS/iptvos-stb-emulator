# Contributing

Thanks for helping. Bug reports, portal compatibility reports and pull requests
are all welcome.

## Clean-room rule

This project re-implements the JavaScript API that MAG-compatible set-top boxes
offer to portals. To keep it free of others' copyright:

- Write the API from **Infomir's public documentation** and from **behaviour
  you observe** against a portal.
- Do **not** copy code, scripts, files or images from other STB emulators
  (closed or open source), Infomir firmware, Ministra/Stalker portal sources,
  or any other portal software. Do not paste decompiled or extracted code.
- If you have studied such code in detail, say so in your pull request.

"MAG" is Infomir's trademark. Do not use it in the product name, icons or
logos. "MAG-compatible" in descriptions is fine.

## Privacy

Do not put real customer data, real MAC addresses, portal account keys or
private portal URLs in issues, logs, screenshots, tests or commits. Use
made-up values (the tests use addresses such as `00:1A:2B:3C:4D:5E`).

## Building and testing

See the "Building" section of the [README](README.md). Before you open a pull
request:

```sh
bash build/ci.sh       # restore (locked), build, unit tests, shim tests
```

On Windows, `./build/ci.ps1 -NoInstall -NoPortal` also publishes the app and
runs the end-to-end test with the local fixture portal ([docs/ci.md](docs/ci.md)).

If you change package references, run `dotnet restore` without
`--locked-mode` once and commit the updated `packages.lock.json` files.

Code that only runs on Windows (WebView2, libmpv, Win32) cannot be tested on
Linux. Put logic that does not need Windows in `IptvOs.StbEmulator.Core` and
cover it with unit tests. In the pull request, say what you ran on Windows
and what you could not test.

## Pull requests

- Branch from `main`; one topic per pull request; small commits.
- Commit messages in English, imperative mood, first line under ~72
  characters.
- CI must pass: `build/ci.sh` and `build/ci.ps1` (on our machines, the
  `local-ci` commit statuses, and in `.github/workflows/ci.yml`; see
  [docs/ci.md](docs/ci.md)).
- A maintainer reviews and merges. Releases are built only by CI.

## Secrets

Never commit keys, tokens, certificates or `.env` files. Code signing happens
only inside GitHub Actions with secrets that maintainers manage; contributors
do not need, and will not get, signing access.

## Licence

By contributing you agree that your contribution is licensed under the MIT
licence of this project.
