using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid.Localization;

namespace CHIFA.Pro.Helpers;

/// <summary>The DevExpress texts the users actually see (group panel, find panel, column menus, filter panel), in French.</summary>
public sealed class FrenchGridLocalizer : GridLocalizer
{
    private static readonly Dictionary<GridStringId, string> Texts = new()
    {
        [GridStringId.GridGroupPanelText] = "Glissez un en-tête de colonne ici pour regrouper",
        [GridStringId.FindControlFindButton] = "Chercher",
        [GridStringId.FindControlClearButton] = "Effacer",
        [GridStringId.FindControlNextButton] = "Suivant",
        [GridStringId.FindControlPrevButton] = "Précédent",
        [GridStringId.FindNullPrompt] = "Rechercher...",
        [GridStringId.FilterPanelCustomizeButton] = "Modifier le filtre",
        [GridStringId.CustomizationCaption] = "Personnalisation",
        [GridStringId.CustomizationColumns] = "Colonnes",
        [GridStringId.PopupFilterAll] = "(Tous)",
        [GridStringId.PopupFilterBlanks] = "(Vides)",
        [GridStringId.PopupFilterNonBlanks] = "(Non vides)",
        [GridStringId.MenuFooterSum] = "Somme",
        [GridStringId.MenuFooterMin] = "Minimum",
        [GridStringId.MenuFooterMax] = "Maximum",
        [GridStringId.MenuFooterCount] = "Nombre",
        [GridStringId.MenuFooterAverage] = "Moyenne",
        [GridStringId.MenuFooterNone] = "Aucun",
        [GridStringId.MenuFooterSumFormat] = "Somme = {0:n2}",
        [GridStringId.MenuFooterMinFormat] = "Min = {0}",
        [GridStringId.MenuFooterMaxFormat] = "Max = {0}",
        [GridStringId.MenuFooterAverageFormat] = "Moyenne = {0:n2}",
        [GridStringId.MenuFooterAddSummaryItem] = "Ajouter un total",
        [GridStringId.MenuFooterClearSummaryItems] = "Effacer les totaux",
        [GridStringId.MenuFooterShow] = "Afficher le pied",
        [GridStringId.MenuFooterHide] = "Masquer le pied",
        [GridStringId.MenuColumnSortAscending] = "Tri croissant",
        [GridStringId.MenuColumnSortDescending] = "Tri décroissant",
        [GridStringId.MenuColumnClearSorting] = "Annuler le tri",
        [GridStringId.MenuColumnClearAllSorting] = "Annuler tous les tris",
        [GridStringId.MenuColumnShowColumn] = "Afficher cette colonne",
        [GridStringId.MenuColumnRemoveColumn] = "Masquer cette colonne",
        [GridStringId.MenuColumnGroup] = "Regrouper par cette colonne",
        [GridStringId.MenuColumnUnGroup] = "Dégrouper",
        [GridStringId.MenuColumnColumnCustomization] = "Choisir les colonnes",
        [GridStringId.MenuColumnBestFit] = "Ajuster la largeur",
        [GridStringId.MenuColumnBestFitAllColumns] = "Ajuster toutes les colonnes",
        [GridStringId.MenuColumnShowAutoFilter] = "Afficher le filtre de colonne",
        [GridStringId.MenuColumnClearFilter] = "Effacer le filtre",
        [GridStringId.MenuColumnFilterEditor] = "Éditeur de filtre...",
        [GridStringId.MenuColumnAutoFilterRowShow] = "Afficher la ligne de filtre",
        [GridStringId.MenuColumnAutoFilterRowHide] = "Masquer la ligne de filtre",
        [GridStringId.MenuColumnFindFilterShow] = "Afficher la recherche",
        [GridStringId.MenuColumnFindFilterHide] = "Masquer la recherche",
        [GridStringId.MenuColumnGroupBox] = "Zone de regroupement",
        [GridStringId.MenuColumnConditionalFormatting] = "Mise en forme conditionnelle",
        [GridStringId.MenuColumnGroupSummaryEditor] = "Totaux par groupe...",
        [GridStringId.MenuColumnGroupIntervalMenu] = "Intervalle de regroupement",
        [GridStringId.MenuColumnGroupIntervalNone] = "Aucun",
        [GridStringId.MenuColumnGroupIntervalDay] = "Jour",
        [GridStringId.MenuColumnGroupIntervalMonth] = "Mois",
        [GridStringId.MenuColumnGroupIntervalYear] = "Année",
        [GridStringId.MenuGroupPanelFullExpand] = "Tout développer",
        [GridStringId.MenuGroupPanelFullCollapse] = "Tout réduire",
        [GridStringId.MenuGroupPanelClearGrouping] = "Annuler le regroupement",
        [GridStringId.MenuGroupPanelShow] = "Afficher la zone de regroupement",
        [GridStringId.MenuGroupPanelHide] = "Masquer la zone de regroupement"
    };

    public override string GetLocalizedString(GridStringId id) =>
        Texts.TryGetValue(id, out var text) ? text : base.GetLocalizedString(id);
}

/// <summary>The filter panel's conditions ("Commence par", "Non"...), in French.</summary>
public sealed class FrenchEditorsLocalizer : Localizer
{
    private static readonly Dictionary<StringId, string> Texts = new()
    {
        [StringId.FilterClauseAnyOf] = "Parmi",
        [StringId.FilterClauseBeginsWith] = "Commence par",
        [StringId.FilterClauseBetween] = "Entre",
        [StringId.FilterClauseBetweenAnd] = "et",
        [StringId.FilterClauseContains] = "Contient",
        [StringId.FilterClauseEndsWith] = "Finit par",
        [StringId.FilterClauseEquals] = "Égal à",
        [StringId.FilterClauseGreater] = "Supérieur à",
        [StringId.FilterClauseGreaterOrEqual] = "Supérieur ou égal à",
        [StringId.FilterClauseIsNotNull] = "Renseigné",
        [StringId.FilterClauseIsNull] = "Vide",
        [StringId.FilterClauseIsNotNullOrEmpty] = "Non vide",
        [StringId.FilterClauseIsNullOrEmpty] = "Vide",
        [StringId.FilterClauseLess] = "Inférieur à",
        [StringId.FilterClauseLessOrEqual] = "Inférieur ou égal à",
        [StringId.FilterClauseLike] = "Ressemble à",
        [StringId.FilterClauseNoneOf] = "Aucun de",
        [StringId.FilterClauseNotBetween] = "Pas entre",
        [StringId.FilterClauseDoesNotContain] = "Ne contient pas",
        [StringId.FilterClauseDoesNotEqual] = "Différent de",
        [StringId.FilterClauseNotLike] = "Ne ressemble pas à",
        [StringId.FilterCriteriaToStringGroupOperatorAnd] = "Et",
        [StringId.FilterCriteriaToStringGroupOperatorOr] = "Ou",
        [StringId.FilterCriteriaToStringUnaryOperatorNot] = "Non",
        [StringId.FilterCriteriaToStringFunctionStartsWith] = "Commence par",
        [StringId.FilterCriteriaToStringFunctionEndsWith] = "Finit par",
        [StringId.FilterCriteriaToStringFunctionContains] = "Contient",
        [StringId.FilterCriteriaToStringFunctionIsNullOrEmpty] = "Est vide"
    };

    public override string GetLocalizedString(StringId id) =>
        Texts.TryGetValue(id, out var text) ? text : base.GetLocalizedString(id);
}
