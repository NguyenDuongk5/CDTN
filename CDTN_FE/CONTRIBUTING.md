# Contributing

## Guidelines

- Preserve the existing project structure and behavior.
- For frontend changes, modify only the requested feature area and avoid unrelated refactoring.
- Keep existing search, pagination, add/remove, account-status, and date functionality intact when updating student lists.
- Do not change backend or database behavior unless explicitly requested.

## Validation

- Run the frontend TypeScript checks and production build after changes.
- Verify the affected UI with representative API data, including grouped, ungrouped, leader, and non-active group states.