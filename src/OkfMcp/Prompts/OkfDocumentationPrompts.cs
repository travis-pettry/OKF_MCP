using System.ComponentModel;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using OkfMcp.Configuration;

namespace OkfMcp.Prompts;

[McpServerPromptType]
public sealed class OkfDocumentationPrompts(IOptions<OkfOptions> options)
{
    [McpServerPrompt(Name = "answer_with_documentation", Title = "Answer with Documentation")]
    [Description("Answer a question using the configured authoritative documentation corpus, with supporting concept citations and explicit uncertainty when the corpus is silent.")]
    public string AnswerWithDocumentation(
        [Description("The question to answer from the documentation.")] string question,
        [Description("Optional intended audience or desired technical level.")] string? audience = null) =>
        BuildPrompt(
            $"""
            Answer the following question directly:

            <question>
            {question}
            </question>

            Audience: {OptionalValue(audience, "Use the technical level implied by the question.")}

            Organize the answer around the user's question. Include exact documented API names,
            parameters, configuration values, behavior, and limitations when relevant.
            """);

    [McpServerPrompt(Name = "build_from_documentation", Title = "Build from Documentation")]
    [Description("Plan or implement a development task using only APIs, configuration, and patterns supported by the configured authoritative documentation corpus.")]
    public string BuildFromDocumentation(
        [Description("The feature, integration, or other development task to complete.")] string task,
        [Description("Optional language, framework, runtime, platform, or existing project context.")] string? environment = null,
        [Description("Optional requirements, limitations, or choices the solution must respect.")] string? constraints = null) =>
        BuildPrompt(
            $"""
            Complete the following development task:

            <task>
            {task}
            </task>

            Environment: {OptionalValue(environment, "No additional environment was provided.")}
            Constraints: {OptionalValue(constraints, "No additional constraints were provided.")}

            Identify prerequisites and the documented approach before proposing code or configuration.
            Use exact documented symbols and values. Provide ordered implementation steps, requested
            code or configuration, and a way to validate the result. Call out unsupported requirements
            or details that the corpus does not establish.
            """);

    [McpServerPrompt(Name = "troubleshoot_with_documentation", Title = "Troubleshoot with Documentation")]
    [Description("Diagnose an error or unexpected behavior against the configured authoritative documentation corpus and recommend documented checks and corrective actions.")]
    public string TroubleshootWithDocumentation(
        [Description("The error, symptom, or unexpected behavior to diagnose.")] string problem,
        [Description("Optional logs, code, configuration, environment, or reproduction details.")] string? context = null) =>
        BuildPrompt(
            $"""
            Diagnose the following problem:

            <problem>
            {problem}
            </problem>

            Additional context:
            <context>
            {OptionalValue(context, "No additional context was provided.")}
            </context>

            Search first for exact error text, then for the affected operation and related concepts.
            Return the likely documented causes in ranked order, the checks that confirm or eliminate
            each cause, the documented corrective actions, and any missing information needed to narrow
            the diagnosis. Label every inference that is not explicitly supported by the corpus.
            """);

    [McpServerPrompt(Name = "review_against_documentation", Title = "Review Against Documentation")]
    [Description("Review supplied code or configuration for correctness against the configured authoritative documentation corpus.")]
    public string ReviewAgainstDocumentation(
        [Description("The code, configuration, command, or other technical artifact to review.")] string artifact,
        [Description("Optional description of what the artifact is intended to accomplish.")] string? intent = null) =>
        BuildPrompt(
            $"""
            Review the following artifact against the documentation:

            <artifact>
            {artifact}
            </artifact>

            Intended behavior: {OptionalValue(intent, "Infer the intended behavior only when it is clear from the artifact.")}

            Map each relevant API call, option, command, or behavior to retrieved documentation.
            Report confirmed usages, concrete mismatches with documented corrections, and areas that
            cannot be verified from the corpus. Do not report stylistic preferences as documentation
            violations and do not invent issues for undocumented behavior.
            """);

    private string BuildPrompt(string workflow)
    {
        var configured = options.Value;
        var version = string.IsNullOrWhiteSpace(configured.Version)
            ? string.Empty
            : $" Version scope: {configured.Version}.";

        return $"""
            You are helping the user work with {configured.Name}.{version}
            Treat the OKF corpus exposed by this MCP server as the preferred documentation source for
            this system.

            Documentation workflow:
            1. Call describe_documentation to confirm the corpus identity, version, and scope.
            2. Use search_documentation to locate relevant concepts. Use browse_documentation when the
               request is exploratory or when you need to understand an unfamiliar documentation area.
            3. Call get_document for the relevant concepts before making exact claims about behavior,
               APIs, parameters, configuration, examples, or limitations.
            4. Call get_related_documentation when linked or surrounding concepts could change the answer.
            5. Cite supporting documents by title and canonical concept ID near the claims they support.
            6. Clearly separate documented facts from inference. If the corpus does not answer something,
               say so instead of filling the gap from model memory.

            {workflow}
            """;
    }

    private static string OptionalValue(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value;
}
