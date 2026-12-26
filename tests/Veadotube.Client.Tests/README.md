# Tests

```bash
dotnet test --solution Veadotube.Client.slnx --filter "TestCategory!=Integration"
```

`LiveTests` runs against a real veadotube mini on this computer and leaves it as it was. Its WebSocket server has to be
on, which it is unless you turned it off. Test one framework at a time, as the runs share the program.

```bash
VEADOTUBE_LIVE_TESTS=1 dotnet test --project tests/Veadotube.Client.Tests -f net11.0 --filter "TestCategory=Integration"
```
