using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using Soenneker.Libvips.Util.Commands.Abstract;
using Soenneker.Utils.PooledStringBuilders;

namespace Soenneker.Libvips.Util.Commands;

/// <inheritdoc cref="ILibvipsCommand" />
public sealed class LibvipsCommand : ILibvipsCommand
{
    private readonly List<string> _arguments = [];
    private readonly List<KeyValuePair<string, string?>> _options = [];
    private ReadOnlyCollection<string>? _readOnlyArguments;
    private ReadOnlyCollection<KeyValuePair<string, string?>>? _readOnlyOptions;

    public string Operation { get; }

    public IReadOnlyList<string> Arguments => _readOnlyArguments ??= _arguments.AsReadOnly();

    public IReadOnlyList<KeyValuePair<string, string?>> Options => _readOnlyOptions ??= _options.AsReadOnly();

    public LibvipsCommand(string operation)
    {
        ValidateOperation(operation);
        Operation = operation;
    }

    public ILibvipsCommand AddArgument(object value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _arguments.Add(Format(value));
        return this;
    }

    public ILibvipsCommand AddOption(string name, object value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(value);
        ValidateName(name, nameof(name));
        _options.Add(new KeyValuePair<string, string?>(name, Format(value)));
        return this;
    }

    public ILibvipsCommand AddFlag(string name, bool enabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ValidateName(name, nameof(name));
        if (enabled)
            _options.Add(new KeyValuePair<string, string?>(name, null));
        return this;
    }

    internal static string Build(ILibvipsCommand command)
    {
        var builtIn = command as LibvipsCommand;
        if (builtIn is null && !IsValidName(command.Operation))
            throw new InvalidOperationException($"'{command.Operation}' is not a valid libvips operation name.");

        var builder = new PooledStringBuilder(stackalloc char[512]);
        try
        {
            builder.Append(command.Operation);
            IReadOnlyList<string> arguments = builtIn?._arguments ?? command.Arguments;
            for (int i = 0; i < arguments.Count; i++)
            {
                builder.Append(' ');
                AppendQuoted(ref builder, arguments[i]);
            }

            IReadOnlyList<KeyValuePair<string, string?>> options = builtIn?._options ?? command.Options;
            for (int i = 0; i < options.Count; i++)
            {
                KeyValuePair<string, string?> option = options[i];
                if (builtIn is null && !IsValidName(option.Key))
                    throw new InvalidOperationException($"'{option.Key}' is not a valid libvips option name.");

                builder.Append(" --");
                builder.Append(option.Key);
                if (option.Value is not null)
                {
                    builder.Append(' ');
                    AppendQuoted(ref builder, option.Value);
                }
            }

            return builder.ToString();
        }
        finally
        {
            builder.Dispose();
        }
    }

    internal static string BuildArgumentString(IReadOnlyList<string> arguments)
    {
        var builder = new PooledStringBuilder(stackalloc char[512]);
        try
        {
            for (var index = 0; index < arguments.Count; index++)
            {
                if (index > 0)
                    builder.Append(' ');
                AppendQuoted(ref builder, arguments[index]);
            }

            return builder.ToString();
        }
        finally
        {
            builder.Dispose();
        }
    }

    public override string ToString() => Build(this);

    private static void AppendQuoted(ref PooledStringBuilder builder, string value)
    {
        bool requiresQuotes = value.Length == 0;
        for (var index = 0; index < value.Length && !requiresQuotes; index++)
            requiresQuotes = char.IsWhiteSpace(value[index]) || value[index] == '"';

        if (!requiresQuotes)
        {
            builder.Append(value);
            return;
        }
        builder.Append('"');
        if (!value.Contains('"') && !value.EndsWith('\\'))
        {
            builder.Append(value);
            builder.Append('"');
            return;
        }

        var backslashCount = 0;

        foreach (char character in value)
        {
            if (character == '\\')
            {
                backslashCount++;
                continue;
            }

            if (character == '"')
            {
                builder.Append('\\', (backslashCount * 2) + 1);
                builder.Append('"');
                backslashCount = 0;
                continue;
            }

            builder.Append('\\', backslashCount);
            builder.Append(character);
            backslashCount = 0;
        }

        builder.Append('\\', backslashCount * 2);
        builder.Append('"');
    }

    internal static void ValidateOperation(string operation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ValidateName(operation, nameof(operation));
    }

    private static string Format(object value) => value switch
    {
        bool boolean => boolean ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    private static void ValidateName(string value, string parameterName)
    {
        if (!char.IsAsciiLetter(value[0]))
            throw new ArgumentException("Names must begin with an ASCII letter.", parameterName);

        if (!IsValidName(value))
            throw new ArgumentException("Names may contain only ASCII letters, digits, hyphens, and underscores.", parameterName);
    }

    private static bool IsValidName(string? value)
    {
        if (string.IsNullOrEmpty(value) || !char.IsAsciiLetter(value[0]))
            return false;

        foreach (char character in value)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_')
                return false;
        }

        return true;
    }
}
