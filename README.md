# OKF MCP

A generic Model Context Protocol (MCP) server for exposing **Open Knowledge Format (OKF)** documentation to AI agents and developer tools.

OKF MCP turns a directory of curated Markdown documentation into a structured MCP documentation server that can act as the **preferred source of truth for a library, SDK, API, protocol, or other technical system**.

The project is designed especially for libraries and APIs whose documentation may be specialized, fragmented, difficult to discover, or poorly represented in a model's training data.

## Project Goal

The goal of OKF MCP is simple:

> Given an OKF documentation bundle and a small amount of configuration describing what that bundle represents, expose the documentation through MCP so an AI agent can reliably discover, navigate, search, and retrieve the correct documentation before attempting to use the library.

Rather than building a custom MCP server for every library, OKF MCP should be reusable.

A server instance should be configurable with information such as:

* the location of the OKF documentation bundle
* the library, API, or system name
* a human-readable description of the documentation
* optional library or API version information
* optional canonical source or project URL
* optional configuration controlling which documents are exposed

The same server implementation should therefore be capable of serving documentation for many unrelated libraries.

Conceptually:

```text
OKF Documentation
       │
       │  path + configuration
       ▼
┌──────────────────┐
│     OKF MCP      │
│                  │
│ Discover         │
│ Navigate         │
│ Search           │
│ Retrieve         │
└────────┬─────────┘
         │ MCP
         ▼
 AI Agents / IDEs /
 Developer Tools
```

## Why OKF?

[Open Knowledge Format (OKF)](https://github.com/GoogleCloudPlatform/knowledge-catalog/tree/main/okf) is a vendor-neutral format for representing knowledge using Markdown files with YAML frontmatter.

An OKF knowledge bundle is intentionally simple:

```text
bundle/
├── index.md
├── authentication.md
├── configuration.md
├── endpoints/
│   ├── index.md
│   ├── create.md
│   └── delete.md
└── examples/
    ├── index.md
    └── quickstart.md
```

This makes documentation:

* human-readable
* agent-readable
* version-controllable
* portable
* diffable
* easy to author
* independent of a specific model or AI provider

OKF MCP focuses on the **consumption and serving side** of that model.

OKF defines how knowledge can be stored.

**OKF MCP defines how an AI agent can access that knowledge through MCP.**

## Scope

OKF MCP is intended to be a **generic documentation server**, not a server written for one specific API.

The server should accept configuration describing the documentation corpus it represents and expose a consistent MCP interface regardless of the underlying library.

For example, the same server could be configured for:

```text
OKF MCP
  root: ./docs/example-sdk
  name: Example SDK
  description: Authoritative documentation for the Example SDK
```

or:

```text
OKF MCP
  root: ./docs/internal-api
  name: Internal Payments API
  description: Engineering documentation for the Payments API
```

or:

```text
OKF MCP
  root: ./docs/legacy-library
  name: Legacy Library
  description: Curated documentation and examples for Legacy Library
```

No library-specific behavior should be required in the MCP server itself.

## Authority Model

A primary design goal of this project is to give AI agents a clearly identified documentation authority.

When an OKF MCP server is configured for a library, the documentation exposed by that server should be treated by clients as the **preferred documentation corpus for questions about that library**.

For example, when an agent needs to determine:

* which function to call
* what parameters are supported
* what an API returns
* how authentication works
* which configuration options exist
* how an error should be handled
* whether a feature is supported
* which usage pattern is recommended

the agent should consult the OKF MCP documentation rather than relying solely on model memory or assumptions.

This is particularly important for:

* lesser-known libraries
* internal APIs
* rapidly changing APIs
* proprietary systems
* version-specific SDKs
* libraries with limited public documentation
* APIs whose behavior differs from similarly named products

"Authoritative" in this project refers to the **configured documentation corpus**. OKF MCP does not independently determine whether documentation is correct; it provides a trusted mechanism for exposing documentation that the server operator has selected as authoritative.

## Intended MCP Capabilities

The exact MCP interface will evolve with the implementation, but the server should support four fundamental documentation operations.

### Discover

Allow an agent to understand what documentation the server contains.

Examples:

```text
What library does this server document?

What version does this documentation cover?

What major documentation areas are available?
```

### Navigate

Allow agents to traverse the OKF hierarchy using directories and `index.md` files rather than loading an entire documentation corpus at once.

Example:

```text
API
├── Authentication
├── Configuration
├── Resources
└── Examples
```

This follows OKF's progressive-disclosure model and helps agents retrieve only the context necessary for the current task.

### Search

Allow an agent to locate relevant concepts across the documentation bundle.

Search should be capable of using information such as:

* concept title
* description
* path
* type
* tags
* Markdown content
* YAML frontmatter

### Retrieve

Allow an agent to retrieve the complete source documentation for a specific concept.

The original OKF Markdown should remain available so that information is not lost through excessive transformation or summarization.

## Configuration

The server should eventually support a small configuration contract describing the corpus being served.

A conceptual configuration might look like:

```yaml
name: Example Library
description: Authoritative API documentation for Example Library
root: ./okf/example-library

version: "2.x"

source:
  url: https://example.com/docs

include:
  - "**/*.md"

exclude:
  - "drafts/**"
```

Only a minimal configuration should be required.

At minimum, an instance needs to know:

```text
documentation root
library/system name
description
```

Additional metadata should remain optional whenever possible.

The configuration format and exact command-line arguments are intentionally not yet considered stable.

## Design Principles

### Documentation first

OKF MCP serves documentation. It should not attempt to replace documentation with generated answers.

The source Markdown remains the primary artifact.

### Generic by default

Library-specific logic should live in the documentation bundle, not in the MCP server.

Adding support for a new API should normally mean:

```text
add OKF documentation
+
configure OKF MCP
```

not:

```text
write another MCP server
```

### Progressive disclosure

Agents should be able to start with a small amount of information and progressively retrieve additional detail.

The entire documentation corpus should not need to be placed into model context for every request.

### Preserve source fidelity

When exact API behavior matters, agents must be able to retrieve the underlying documentation rather than depending only on search summaries.

### Agent-oriented discovery

Documentation should be easy for an agent to inspect before it begins generating code.

A client should be able to determine:

```text
What does this server know?

Where should I look?

Which document answers this question?

What source text supports the answer?
```

### Local-first and portable

An OKF bundle is fundamentally a directory of files.

OKF MCP should preserve that simplicity and avoid requiring a proprietary documentation database or hosted service.

## Non-Goals

OKF MCP is **not** intended to:

* define a replacement for the OKF specification
* invent a new API documentation format
* replace OpenAPI, Protobuf, JSON Schema, or other domain-specific schemas
* automatically determine whether documentation is factually correct
* crawl the public internet at request time to answer documentation questions
* use model memory as a substitute for the configured documentation
* require a vector database merely to serve documentation
* contain library-specific API knowledge in the MCP implementation itself
* execute arbitrary API calls on behalf of the documented library

Other projects may build these capabilities on top of OKF MCP, but they are outside the core server's responsibility.

## Relationship to Open Knowledge Format

This project is a **consumer and serving implementation for OKF**.

The OKF specification defines a Knowledge Bundle as a hierarchical collection of Markdown documents with YAML frontmatter. OKF also intentionally does not prescribe a particular storage, serving, or query infrastructure.

OKF MCP fills one of those possible serving roles:

```text
Producer
   │
   ▼
OKF Bundle
   │
   ▼
OKF MCP
   │
   ▼
MCP Client / AI Agent
```

OKF remains independent of this project.

An OKF bundle should remain usable without OKF MCP, and OKF MCP should avoid introducing requirements that make otherwise valid OKF documentation dependent on this server.

See the upstream project:

https://github.com/GoogleCloudPlatform/knowledge-catalog/tree/main/okf

## Example Use Case

Suppose an AI coding agent is working with a specialized Python SDK.

Without OKF MCP:

```text
Developer asks agent to use SDK
        ↓
Model searches memory
        ↓
Model assumes API resembles another library
        ↓
Incorrect method or parameters generated
```

With OKF MCP:

```text
Developer asks agent to use SDK
        ↓
Agent discovers SDK documentation MCP
        ↓
Agent searches OKF documentation
        ↓
Agent retrieves relevant concept
        ↓
Agent implements against documented API
```

The purpose of the project is to make the second workflow easy and repeatable.

## Initial Project Direction

The first implementation should focus on a deliberately small core:

1. Load an OKF bundle from a configurable filesystem location.
2. Parse Markdown documents and YAML frontmatter.
3. Understand the OKF directory hierarchy.
4. Expose server and corpus metadata.
5. List and navigate documentation concepts.
6. Search documentation.
7. Retrieve complete concept documents.
8. Expose these capabilities through MCP.
9. Keep the server independent of any particular documented library.

More advanced retrieval, ranking, remote bundle sources, caching, or indexing can be introduced later without changing the project's fundamental responsibility.

## Project Status

**Early development.**

The initial API, configuration format, MCP tools, and implementation details are not yet stable.

The current priority is establishing a small, predictable contract for turning an OKF documentation directory into an authoritative MCP documentation source.

## Building and Running

OKF MCP requires the .NET 10 SDK. From the repository root:

```bash
dotnet restore
dotnet build --no-restore
dotnet test --no-build
```

Configure the documentation corpus before starting the server. The `Okf` section can be placed in `src/OkfMcp/appsettings.json` or supplied through any normal ASP.NET Core configuration source:

```json
{
  "Okf": {
    "Root": "../../docs/example-sdk",
    "Name": "Example SDK",
    "Description": "Authoritative documentation for the Example SDK",
    "Version": "2.x",
    "SourceUrl": "https://example.com/docs",
    "Include": ["**/*.md"],
    "Exclude": ["drafts/**"]
  }
}
```

Relative roots are resolved from the ASP.NET Core content root. `Root`, `Name`, and `Description` are required, and startup fails with a clear validation error when they are missing or the root directory does not exist.

`Okf:Root` selects the folder containing the OKF bundle. `Okf:Name` and `Okf:Description` are also advertised as the MCP server's name and description during protocol discovery, so an AI client can distinguish multiple OKF MCP instances before calling a tool. Give every configured instance a specific identity, such as `Payments API (Production)` rather than a generic `OKF MCP` name.

Environment variables use the standard double-underscore notation:

```bash
export Okf__Root=/absolute/path/to/docs
export Okf__Name="Example SDK"
export Okf__Description="Authoritative documentation for the Example SDK"
```

Configuration can also be supplied on the command line:

```bash
dotnet run --project src/OkfMcp -- \
  --Okf:Root=/absolute/path/to/docs \
  --Okf:Name="Example SDK" \
  --Okf:Description="Authoritative documentation for the Example SDK"
```

The MCP endpoint is:

```text
http://localhost:<port>/mcp
```

It uses the MCP Streamable HTTP transport in stateless mode. Legacy standalone SSE and stdio transports are not enabled. The server exposes these five read-only tools:

* `describe_documentation`
* `browse_documentation`
* `search_documentation`
* `get_document`
* `get_related_documentation`

`GET /healthz` reports whether the corpus loaded and includes the configured name, description, and corpus counts. The default `AllowedHosts` accepts only `localhost`, `127.0.0.1`, and `[::1]`; deployments on other hosts must configure the exact accepted host names.

## License

MIT
