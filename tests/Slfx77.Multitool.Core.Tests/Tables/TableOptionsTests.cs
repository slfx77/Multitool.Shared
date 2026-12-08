// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Checks the table options' defaults and that only defined values are taken.</summary>
public sealed class TableOptionsTests
{
    /// <summary>A table starts as a flat list without checks or check-all, with one selectable row.</summary>
    [Fact]
    public void DefaultsAreAFlatOneRowSelectionListWithoutChecks()
    {
        var options = new TableOptions();

        Assert.Equal(TableCheckMode.None, options.Checks);
        Assert.Equal(TableCheckAll.None, options.CheckAll);
        Assert.Equal(TableExpansion.None, options.Expansion);
        Assert.Equal(TableSelection.One, options.Selection);
        Assert.Null(options.TieBreakColumnId);
    }

    /// <summary>The check-all and selection options keep the values they are given.</summary>
    [Fact]
    public void CheckAllAndSelectionKeepTheirValues()
    {
        var options = new TableOptions
        {
            Checks = TableCheckMode.Rows,
            CheckAll = TableCheckAll.Header,
            Selection = TableSelection.None
        };

        Assert.Equal(TableCheckAll.Header, options.CheckAll);
        Assert.Equal(TableSelection.None, options.Selection);
    }

    /// <summary>A value outside an option's enumeration is rejected where it is set.</summary>
    [Fact]
    public void UndefinedValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TableOptions { CheckAll = (TableCheckAll)7 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TableOptions { Selection = (TableSelection)7 });
    }
}
