---
name: write-code
description: Implement and validate code changes in homewizard-data, following repository conventions and behavior-focused test naming.
---

# Write code

Use this skill when implementing, fixing, or refactoring code in this repository.
Read `AGENTS.md` and the relevant code and tests first. Follow the existing
component architecture and preserve its public API and stored measurement schema
unless the request explicitly requires a change.

1. Identify the desired behavior and relevant edge cases. Reuse existing
   patterns and helpers, make focused changes, and update directly related
   documentation.
2. Add focused tests for new or corrected behavior. Cover meaningful boundaries,
   missing data, and error paths when relevant. Avoid tests of implementation
   details or trivial language behavior.
3. When a new test project must be created, follow the existing structure and naming
   conventions. 
   Unit tests projects should have the name of the project for which the tests are written; 
   they should be suffixed with `.Tests.Unit`.
   Integration tests projects should have the `.Tests.Integration` suffix.
   Ensure it integrates with the shared test helpers and is discoverable 
   by the repository's test runner.
4. Group tests by the functionality under test, with separate test classes for
   distinct behaviors such as daily and yearly aggregation. Use the existing
   xUnit test project and shared test helpers where applicable.
5. Prefer test names in the form `Method_State_Behavior`: identify the method,
   scenario, and expected outcome, separated by underscores. For example:
   `GetDailyElectricityData_NoReadings_ReturnsEmptyResult`. A clear
   `Should<Behavior>When<State>` name is also acceptable where it fits the
   surrounding tests. Describe the behavior, not the history of the change.
6. Run the smallest relevant tests and build. For energy API unit tests, run
   from the repository root:

   ```powershell
   dotnet test .\energy-api\src\Fg.Homewizard.EnergyApi\Fg.Homewizard.EnergyApi.Tests\Fg.Homewizard.EnergyApi.Tests.Unit.csproj
   ```

   Run the relevant component solution build after C# changes, as described in
   `AGENTS.md`. Report any failed or unrun checks explicitly.
