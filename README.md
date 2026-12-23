# Casework Platform

A program for a public office that receives requests from citizens, such as a residence certificate or a building permit, and follows each one until it is closed.

This is a portfolio demonstration with invented data. It has never been used by a real public office. There is no online demo.

![Back-office dashboard with the number of cases by status and the most recent ones](docs/img/admin-dashboard.png)

## How it works

1. A clerk opens a case for a citizen and submits it.
2. An officer reviews it and can ask for more information.
3. A supervisor approves or rejects it. Whoever reviewed the case cannot also approve it.
4. The case is archived. Steps that are not allowed are blocked.
5. Every change is recorded, and late cases are marked as overdue.

## Try it

You need Docker. For the back-office screens you also need the .NET 9 SDK.

```bash
docker compose up -d
dotnet run --project src/Casework.Admin --urls http://localhost:5200
```

- Back-office: `http://localhost:5200`
- API reference: `http://localhost:8081/scalar/v1`

The first start takes a couple of minutes. Wait for the API to answer before opening the back-office, because the API creates the database.

## Built with

C#, .NET 9, ASP.NET Core, Entity Framework Core, SQL Server, Keycloak and Docker.

## What works and what doesn't

- Works: the full life of a case, attachments, history, separate data for each office in the API, unit and integration tests.
- The back-office has no login. It shows the cases of all offices, and there the "reviewer cannot approve" rule does not apply. The rule is enforced only in the API.
- Citizens have no page of their own: a clerk enters the case.
- Registration with an external protocol system is simulated.
- Keycloak starts with Docker, but the API uses local test tokens unless you change a setting.

More: [technical details](docs/DETAILS.md).
