# Flashcard Trainer

[![CI](https://github.com/vkramar-dev/flashcard-trainer/actions/workflows/ci.yml/badge.svg)](https://github.com/vkramar-dev/flashcard-trainer/actions/workflows/ci.yml)
[![End-to-End Tests](https://github.com/vkramar-dev/flashcard-trainer/actions/workflows/e2e-tests.yml/badge.svg)](https://github.com/vkramar-dev/flashcard-trainer/actions/workflows/e2e-tests.yml)

Create sets of flashcards, train with them, and see which cards still need practice.

**[Open the application](https://flashcard-trainer.online)** · [Architecture](#architecture) · [Run it locally](#run-it-locally) · [Tests](#tests) · [Known limitations](#known-limitations)

![Sets of cards with learning progress](docs/images/sets.png)

| Training | Statistics |
|---|---|
| ![A card in a training session](docs/images/training.png) | ![Statistics of a set with its hardest cards](docs/images/statistics.png) |

## Features

- **Training:** cards you know well appear less often, mistakes can be repeated in a separate round, and a page refresh does not lose the session.
- **Help on the card:** reveal the first letters of the answer, or correct a card without leaving the training.
- **Sets and statistics:** CSV import and export, progress of every set, the hardest cards.
- **Accounts:** registration with an email code, Google sign-in, password reset, account deletion.
- **Interface:** nine languages, nine color schemes, desktop and mobile layouts.

## Architecture

```mermaid
flowchart LR
    UI["React"] -->|HTTPS| API["WebApi"]
    API -->|IBIZ.Core| BIZ["BIZ.Core"]
    BIZ -->|IDAL.Auth| AUTH["DAL.Auth"]
    BIZ -->|IDAL.Learning| LEARN["DAL.Learning"]
    AUTH --> SQL[("SQL Server")]
    LEARN --> MONGO[("MongoDB")]
```

The labels on the backend arrows are projects with interfaces. The business logic in `BIZ.Core` does not reference the data access projects, and only `WebApi` connects the parts at startup. Services know nothing about HTTP: they throw ordinary exceptions, and [one place](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.WebApi/Extensions/ExceptionHandlingExtensions.cs) turns them into responses.

| Part | Technology |
|---|---|
| [Frontend](frontend/src) | React 18, TypeScript, Redux Toolkit, Material UI, Vite |
| [API](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.WebApi) and [business logic](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.BIZ.Core) | .NET 11, ASP.NET Core minimal API |
| [Accounts](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.DAL.Auth) | SQL Server, Entity Framework Core, ASP.NET Core Identity |
| [Sets, cards and settings](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.DAL.Learning) | MongoDB |

### What happens when you answer a card

1. The [frontend](frontend/src/features/training/trainingSlice.ts) shows the next card at once and sends the answer in the background.
2. The [endpoint](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.WebApi/Endpoints/TrainingEndpoints.cs) takes the user from the access token. After the request has arrived, closing the page does not cancel it.
3. The [training service](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.BIZ.Core/TrainingService.cs) calculates the new progress. A new card becomes learnt after three "I know this" answers in a row.
4. One MongoDB transaction updates the card and, if needed, the number of learnt cards in the set.

If two answers conflict, the service reads the card again and repeats the calculation. If it is unknown whether a commit succeeded, only the [commit is repeated](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.DAL.Learning/Database/LearningSession.cs), because repeating the answer could count it twice.

### Why two databases

ASP.NET Core Identity with SQL Server is a proven way to store accounts. Learning data is different: it always belongs to one user, and every answer is a write. In MongoDB it does not load the accounts database, and it can be sharded by user. The price is two databases to run and back up. No operation needs a transaction across both: [deleting an account](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.BIZ.Core/AccountService.cs) removes the cards first and the account last, so a failed deletion can be repeated.

### Why editing a set locks the account

An account can store 1,000,000 characters. Suppose 500 are left, and two imports into different sets add 300 each. Both pass the check, but only one fits.

So creating, editing and importing [first update one lock document of the account](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.BIZ.Core/SetsService.cs) in their transaction. Parallel changes conflict on it, and the later one starts again and sees the new total. Answers do not change the text of cards, so they skip this lock. [Tests](backend/KramarDev.FlashcardTrainer/Tests/KramarDev.FlashcardTrainer.IntegrationTests/ParallelChangesTests.cs) run such changes against real databases.

### Sessions

The access token is in an `HttpOnly`, `Secure`, `SameSite=Strict` cookie, so scripts cannot read it. A password reset or the deletion of the account revokes all earlier tokens. Revocations are stored in SQL Server and checked in memory, which assumes a single instance of the API.

## Run it locally

You need only Docker.

1. Create a file named `.env` in the root of the repository (Git ignores it). Use only letters and digits in the values:

   ```dotenv
   MSSQL_SA_PASSWORD=<at least 8 characters: upper case, lower case and digits>
   JWT_TOKEN_KEY=<at least 64 random characters>
   TEST_USER_PASSWORD_1=<6 to 32 characters>
   TEST_USER_PASSWORD_2=<6 to 32 characters>
   ```

2. Start the application:

   ```shell
   docker compose -f docker-compose.e2e.yml up -d --build --wait
   ```

3. Open <https://localhost:7292> and accept the local certificate. "Not found" is the expected answer there.
4. Open <https://localhost:3000> and sign in as `e2e-test@example.com` with the password from `TEST_USER_PASSWORD_2`. Emails and Google sign-in need real keys and do not work here.

To stop the application and **delete its data**:

```shell
docker compose -f docker-compose.e2e.yml down -v
```

<details>
<summary><b>Run from source</b></summary>

You need the .NET SDK 11.0.1xx, Node.js 22 or later, and Docker. If the application runs in Docker, stop it first: the ports are the same.

1. Start the databases. The password of SQL Server is in the `Testing` profile in [launchSettings.json](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.WebApi/Properties/launchSettings.json):

   ```shell
   docker run -d --name flashcard-sqlserver -p 127.0.0.1:14333:1433 -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=<password>" mcr.microsoft.com/mssql/server:2022-latest
   docker run -d --name flashcard-mongodb -p 127.0.0.1:27017:27017 mongo:8 --replSet rs0
   ```

2. After a few seconds, turn MongoDB into a replica set, which transactions require:

   ```shell
   docker exec flashcard-mongodb mongosh --quiet --eval "rs.initiate({ _id: 'rs0', members: [{ _id: 0, host: 'localhost:27017' }] })"
   ```

3. Start the backend. It creates the tables, the collections and two test users:

   ```shell
   dotnet dev-certs https --trust
   cd backend/KramarDev.FlashcardTrainer
   dotnet run --project KramarDev.FlashcardTrainer.WebApi --launch-profile Testing
   ```

4. Start the frontend in another terminal (in Bash, use `export VITE_API_BASE_URL=https://localhost:7292/api`):

   ```powershell
   cd frontend
   npm ci
   $env:VITE_API_BASE_URL = "https://localhost:7292/api"
   npm run dev
   ```

5. Open <https://localhost:3000> and sign in with a user from [appsettings.Testing.json](backend/KramarDev.FlashcardTrainer/KramarDev.FlashcardTrainer.WebApi/appsettings.Testing.json).

</details>

<details>
<summary><b>Configuration for other environments</b></summary>

The settings files contain `***` instead of secrets. The values come from environment variables:

| Variable | Meaning |
|---|---|
| `ConnectionStrings__FC_AuthDb` | SQL Server |
| `ConnectionStrings__FC_LearningDb` | MongoDB, with the database name in the address |
| `JWTSettings__FC_TokenKey` | Key that signs access tokens, at least 64 characters |
| `Resend__FC_ApiKey`, `Resend__FC_FromEmail` | [Resend](https://resend.com) key and the sender of emails |
| `GoogleAuth__FC_ClientId` | Google client ID, the same as `VITE_GOOGLE_CLIENT_ID` in the frontend |
| `PasswordRecovery__FrontendBaseUrl` | Frontend address for the links in password reset emails |
| `LogApi__Url`, `LogApi__Secret` | Log server, only in `Production` |

</details>

## Tests

| Tests | What they check |
|---|---|
| [Unit](backend/KramarDev.FlashcardTrainer/Tests/KramarDev.FlashcardTrainer.UnitTests) | Business logic, with fakes instead of databases |
| [Integration](backend/KramarDev.FlashcardTrainer/Tests/KramarDev.FlashcardTrainer.IntegrationTests) | The whole API with real SQL Server and MongoDB, started by Testcontainers |
| [End-to-end](e2e-tests/tests) | The whole application in Chromium, Firefox and WebKit, with Playwright |
| [Load](backend/KramarDev.FlashcardTrainer/Tests/KramarDev.FlashcardTrainer.LoadTests) | Hundreds of users who train at the same time, with [LoadTest Engine](https://github.com/vkramar-dev/loadtest-engine) by the same author |

GitHub Actions runs all of them except the load tests on every push and pull request to `main`.

Unit and integration tests, with Docker running:

```shell
cd backend/KramarDev.FlashcardTrainer
dotnet test --project Tests/KramarDev.FlashcardTrainer.UnitTests
dotnet test --project Tests/KramarDev.FlashcardTrainer.IntegrationTests
```

End-to-end tests, with the application [running in Docker](#run-it-locally):

```shell
cd e2e-tests
npm ci
npx playwright install
node --env-file=../.env node_modules/@playwright/test/cli.js test
```

## Known limitations

Both are the price of a deliberately simple solution:

- **The last save wins.** If a set is open for editing in two tabs, saving the older one removes the changes made in the other. A set has only one owner, so this is rare.
- **Answers are saved in the background.** Statistics opened right after a session can miss the last answer. If an answer cannot be saved, the application shows an error but does not send it again.

## License

[MIT](LICENSE). The [fonts](frontend/public/fonts) have their own license, the [SIL Open Font License](frontend/public/fonts/OFL.txt).
