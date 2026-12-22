// Copyright (c) 2024-2026 RWS Holdings plc and its subsidiaries.
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation;
using System.Text.RegularExpressions;
using Tridion.TCMRemote.OpenApiTCM30;

namespace Tridion.TCMRemote.HelperClasses
{
    /// <summary>
    /// Places Component Presentations on Pages, honouring the Region Schema constraints of the Page.
    /// Based on the PageBuilder of the Tridion Sites Content Manager MCP server, using only the REST API.
    /// </summary>
    internal sealed class TcmPageBuilder
    {
        internal const string NullUri = "tcm:0-0-0";
        private static readonly Regex ItemPart = new Regex(@"^tcm:\d+-(\d+(-\d+)?)", RegexOptions.Compiled);

        private readonly OpenApiTCM30Client _api;
        private readonly Action<string> _warn;
        private readonly Dictionary<string, Schema> _schemas = new Dictionary<string, Schema>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string?> _componentSchemas = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        internal TcmPageBuilder(OpenApiTCM30Client api, Action<string> warn)
        {
            _api = api;
            _warn = warn;
        }

        /// <summary>One placed Component Presentation, for reporting.</summary>
        internal sealed class Placement
        {
            internal Placement(string componentId, string componentTemplateId, string region) { ComponentId = componentId; ComponentTemplateId = componentTemplateId; Region = region; }
            internal string ComponentId { get; }
            internal string ComponentTemplateId { get; }
            internal string Region { get; }
        }

        /// <summary>True when both TCM URIs point to the same item, ignoring publication and version.</summary>
        internal static bool SameItem(string? a, string? b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            var ma = ItemPart.Match(a!.Trim());
            var mb = ItemPart.Match(b!.Trim());
            if (!ma.Success || !mb.Success) return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            // tcm:1-2 and tcm:1-2-16 are the same component
            return Normalize(ma.Groups[1].Value) == Normalize(mb.Groups[1].Value);
        }

        private static string Normalize(string itemPart) => itemPart.EndsWith("-16", StringComparison.Ordinal) ? itemPart.Substring(0, itemPart.Length - 3) : itemPart;

        internal static bool IsNull(Link? link) => link == null || string.IsNullOrEmpty(link.IdRef) || link.IdRef == NullUri;

        /// <summary>The Region Schema of a page, or null for a legacy page without one.</summary>
        internal Schema? GetPageSchema(Page page) => IsNull(page.RegionSchema) ? null : GetSchema(page.RegionSchema);

        private Schema GetSchema(Link link)
        {
            if (link is ExpandableLink { ExpandedData: Schema expanded } && expanded.RegionDefinition != null)
            {
                _schemas[link.IdRef] = expanded;
                return expanded;
            }
            if (!_schemas.TryGetValue(link.IdRef, out var schema))
            {
                schema = (Schema)_api.GetItemAsync(link.IdRef.Replace(":", "_"), null).GetAwaiter().GetResult();
                _schemas[link.IdRef] = schema;
            }
            return schema;
        }

        private string? GetComponentSchemaId(string componentId)
        {
            if (!_componentSchemas.TryGetValue(componentId, out var schemaId))
            {
                try
                {
                    schemaId = (_api.GetItemAsync(componentId.Replace(":", "_"), null).GetAwaiter().GetResult() as Component)?.Schema?.IdRef;
                }
                catch (Exception ex)
                {
                    _warn($"Could not read component {componentId}: {ex.Message}");
                    schemaId = null;
                }
                _componentSchemas[componentId] = schemaId;
            }
            return schemaId;
        }

        /// <summary>Makes sure the page has an (empty) EmbeddedRegion for every region its Region Schema defines.</summary>
        internal void EnsureRegions(Page page, Schema pageSchema)
        {
            page.ComponentPresentations ??= new List<ComponentPresentation>();
            page.Regions ??= new List<Region>();
            EnsureRegions(page.Regions, pageSchema.RegionDefinition?.NestedRegions);
        }

        private void EnsureRegions(ICollection<Region> regions, ICollection<NestedRegion>? nestedRegions)
        {
            if (nestedRegions == null) return;
            foreach (var nested in nestedRegions)
            {
                var region = regions.OfType<EmbeddedRegion>().FirstOrDefault(r => r.RegionName == nested.RegionName);
                if (region == null)
                {
                    region = new EmbeddedRegion
                    {
                        RegionName = nested.RegionName,
                        RegionSchema = new Link { IdRef = nested.RegionSchema?.IdRef ?? NullUri, Title = nested.RegionSchema?.Title },
                        ComponentPresentations = new List<ComponentPresentation>(),
                        Regions = new List<Region>()
                    };
                    regions.Add(region);
                }
                region.ComponentPresentations ??= new List<ComponentPresentation>();
                region.Regions ??= new List<Region>();
                if (nested.RegionSchema != null && !IsNull(nested.RegionSchema))
                    EnsureRegions(region.Regions, GetSchema(nested.RegionSchema).RegionDefinition?.NestedRegions);
            }
        }

        /// <summary>
        /// Adds components to the page. With regionName the components go in that region; otherwise in the region that
        /// already holds a component of the same schema (a prototype), else a region constrained to that schema, else the
        /// top level when allowed, else the first region whose constraints accept the component's schema. With replaceExisting,
        /// Component Presentations in the target that use a component of the same schema are removed first.
        /// </summary>
        internal List<Placement> AddComponents(Page page, IEnumerable<Component> components, string? regionName, string? componentTemplateId, bool replaceExisting)
        {
            var placements = new List<Placement>();
            page.ComponentPresentations ??= new List<ComponentPresentation>();
            var pageSchema = GetPageSchema(page);
            if (pageSchema != null)
                EnsureRegions(page, pageSchema);
            else if (!string.IsNullOrEmpty(regionName))
                throw new ArgumentException("The page has no Region Schema, so it has no regions; omit -RegionName.");

            foreach (var component in components)
            {
                ICollection<ComponentPresentation> target;
                Link? ctLink;
                string where;

                if (pageSchema == null)
                {
                    target = page.ComponentPresentations;
                    ctLink = null;
                    where = "(page)";
                }
                else if (!string.IsNullOrEmpty(regionName))
                {
                    var region = FindRegion(regionName!, page.Regions, pageSchema.RegionDefinition?.NestedRegions, out var definition)
                                 ?? throw new ArgumentException($"The page has no region '{regionName}'. Regions: {string.Join(", ", RegionNames(page.Regions))}.");
                    if (!CanContain(component.Schema, definition, out ctLink) && string.IsNullOrEmpty(componentTemplateId))
                        throw new ArgumentException($"Region '{region.RegionName}' does not allow component {component.Id} with schema {component.Schema?.Title ?? component.Schema?.IdRef}; give -ComponentTemplateId to place it anyway, or choose another region.");
                    target = region.ComponentPresentations;
                    where = region.RegionName;
                }
                else if (FindRegionWithSameSchema(component.Schema, page.Regions, out var sameSchemaCt) is { } sameSchemaRegion)
                {
                    // a prototype shows where this kind of component belongs: same region, same template
                    target = sameSchemaRegion.ComponentPresentations;
                    ctLink = sameSchemaCt;
                    where = sameSchemaRegion.RegionName;
                }
                else if (FindRegion(component.Schema, page.Regions, pageSchema.RegionDefinition?.NestedRegions, out ctLink, exactSchemaOnly: true) is { } exactRegion)
                {
                    target = exactRegion.ComponentPresentations;
                    where = exactRegion.RegionName;
                }
                else if (CanContain(component.Schema, pageSchema.RegionDefinition, out ctLink))
                {
                    target = page.ComponentPresentations;
                    where = "(page)";
                }
                else
                {
                    var region = FindRegion(component.Schema, page.Regions, pageSchema.RegionDefinition?.NestedRegions, out ctLink)
                                 ?? throw new ArgumentException($"No region of the page allows component {component.Id} with schema {component.Schema?.Title ?? component.Schema?.IdRef}. Regions: {string.Join(", ", RegionNames(page.Regions))}.");
                    target = region.ComponentPresentations;
                    where = region.RegionName;
                }

                if (replaceExisting)
                {
                    var replaced = target.Where(cp => !IsNull(cp.Component) && SameItem(GetComponentSchemaId(cp.Component.IdRef), component.Schema?.IdRef)).ToList();
                    foreach (var cp in replaced)
                    {
                        target.Remove(cp);
                        // reuse the template of the replaced presentation when nothing better is known
                        if (IsNull(ctLink) && !IsNull(cp.ComponentTemplate)) ctLink = cp.ComponentTemplate;
                    }
                    if (replaced.Count > 0)
                        _warn($"Replaced {replaced.Count} component presentation(s) in {where}: {string.Join(", ", replaced.Select(cp => $"{cp.Component.IdRef} [{cp.Component.Title}]"))}");
                }

                var ct = !string.IsNullOrEmpty(componentTemplateId)
                    ? new Link { IdRef = TcmJson.InContextOf(componentTemplateId!.Trim(), page.Id) }
                    : ctLink == null ? new Link { IdRef = NullUri } : new Link { IdRef = ctLink.IdRef, Title = ctLink.Title };
                if (pageSchema == null && ct.IdRef == NullUri)
                    _warn($"Component {component.Id} is placed without a Component Template on a page without Region Schema; give -ComponentTemplateId if the page template needs one.");

                target.Add(new ComponentPresentation { Component = new Link { IdRef = component.Id, Title = component.Title }, ComponentTemplate = ct });
                placements.Add(new Placement(component.Id, ct.IdRef, where));
            }
            return placements;
        }

        /// <summary>Removes the Component Presentations of the given components, in one region or the whole page.</summary>
        internal int RemoveComponents(Page page, IEnumerable<string> componentIds, string? regionName)
        {
            var ids = componentIds.ToList();
            if (!string.IsNullOrEmpty(regionName))
            {
                var pageSchema = GetPageSchema(page) ?? throw new ArgumentException("The page has no Region Schema, so it has no regions; omit -RegionName.");
                var region = FindRegion(regionName!, page.Regions, pageSchema.RegionDefinition?.NestedRegions, out _)
                             ?? throw new ArgumentException($"The page has no region '{regionName}'. Regions: {string.Join(", ", RegionNames(page.Regions))}.");
                return Remove(region.ComponentPresentations, region.Regions, ids);
            }
            return Remove(page.ComponentPresentations, page.Regions, ids);
        }

        private static int Remove(ICollection<ComponentPresentation>? cps, ICollection<Region>? regions, List<string> ids)
        {
            int removed = 0;
            if (cps != null)
            {
                foreach (var cp in cps.Where(cp => !IsNull(cp.Component) && ids.Any(id => SameItem(id, cp.Component.IdRef))).ToList())
                {
                    cps.Remove(cp);
                    removed++;
                }
            }
            if (regions != null)
                foreach (var region in regions.OfType<EmbeddedRegion>())
                    removed += Remove(region.ComponentPresentations, region.Regions, ids);
            return removed;
        }

        private bool CanContain(Link? schemaLink, RegionDefinition? definition, out Link? ctLink, bool exactSchemaOnly = false)
        {
            ctLink = null;
            var constraints = definition?.ComponentPresentationConstraints ?? new List<ComponentPresentationConstraint>();
            var occurrence = constraints.OfType<OccurrenceConstraint>().FirstOrDefault();
            if (occurrence != null && occurrence.MaxOccurs == 0)
                return false;

            var typeConstraints = constraints.OfType<TypeConstraint>().ToList();
            if (typeConstraints.Count == 0)
                return !exactSchemaOnly; // any schema, templateless

            bool anySchema = false;
            foreach (var constraint in typeConstraints)
            {
                if (IsNull(constraint.BasedOnSchema))
                {
                    ctLink ??= IsNull(constraint.BasedOnComponentTemplate) ? null : constraint.BasedOnComponentTemplate;
                    anySchema = true;
                }
                else if (SameItem(constraint.BasedOnSchema.IdRef, schemaLink?.IdRef))
                {
                    ctLink = IsNull(constraint.BasedOnComponentTemplate) ? null : constraint.BasedOnComponentTemplate;
                    return true;
                }
            }
            return anySchema && !exactSchemaOnly;
        }

        private EmbeddedRegion? FindRegion(Link? schemaLink, ICollection<Region>? regions, ICollection<NestedRegion>? nestedRegions, out Link? ctLink, bool exactSchemaOnly = false)
        {
            ctLink = null;
            if (regions == null || nestedRegions == null) return null;
            foreach (var region in regions.OfType<EmbeddedRegion>())
            {
                var nested = nestedRegions.FirstOrDefault(n => n.RegionName == region.RegionName);
                if (nested?.RegionSchema == null || IsNull(nested.RegionSchema)) continue;
                var regionSchema = GetSchema(nested.RegionSchema);
                if (CanContain(schemaLink, regionSchema.RegionDefinition, out ctLink, exactSchemaOnly))
                    return region;
                var inner = FindRegion(schemaLink, region.Regions, regionSchema.RegionDefinition?.NestedRegions, out ctLink, exactSchemaOnly);
                if (inner != null) return inner;
            }
            return null;
        }

        private EmbeddedRegion? FindRegionWithSameSchema(Link? schemaLink, ICollection<Region>? regions, out Link? ctLink)
        {
            ctLink = null;
            if (regions == null || schemaLink == null) return null;
            foreach (var region in regions.OfType<EmbeddedRegion>())
            {
                var match = region.ComponentPresentations?.FirstOrDefault(cp => !IsNull(cp.Component) && SameItem(GetComponentSchemaId(cp.Component.IdRef), schemaLink.IdRef));
                if (match != null)
                {
                    ctLink = IsNull(match.ComponentTemplate) ? null : match.ComponentTemplate;
                    return region;
                }
                var inner = FindRegionWithSameSchema(schemaLink, region.Regions, out ctLink);
                if (inner != null) return inner;
            }
            return null;
        }

        private EmbeddedRegion? FindRegion(string regionName, ICollection<Region>? regions, ICollection<NestedRegion>? nestedRegions, out RegionDefinition? definition)
        {
            definition = null;
            if (regions == null || nestedRegions == null) return null;
            foreach (var region in regions.OfType<EmbeddedRegion>())
            {
                var nested = nestedRegions.FirstOrDefault(n => n.RegionName == region.RegionName);
                if (nested?.RegionSchema == null || IsNull(nested.RegionSchema)) continue;
                var regionSchema = GetSchema(nested.RegionSchema);
                if (string.Equals(region.RegionName, regionName, StringComparison.OrdinalIgnoreCase))
                {
                    definition = regionSchema.RegionDefinition;
                    return region;
                }
                var inner = FindRegion(regionName, region.Regions, regionSchema.RegionDefinition?.NestedRegions, out definition);
                if (inner != null) return inner;
            }
            return null;
        }

        private static IEnumerable<string> RegionNames(ICollection<Region>? regions)
        {
            if (regions == null) yield break;
            foreach (var region in regions)
            {
                yield return region.RegionName;
                if (region is EmbeddedRegion embedded)
                    foreach (var inner in RegionNames(embedded.Regions))
                        yield return $"{region.RegionName}/{inner}";
            }
        }

        /// <summary>A plain description of a page's presentations and regions.</summary>
        internal static PSObject Describe(Page page)
        {
            var result = new PSObject();
            result.Properties.Add(new PSNoteProperty("PageId", page.Id));
            result.Properties.Add(new PSNoteProperty("Title", page.Title));
            result.Properties.Add(new PSNoteProperty("FileName", page.FileName));
            result.Properties.Add(new PSNoteProperty("PageTemplate", LinkText(page.PageTemplate)));
            result.Properties.Add(new PSNoteProperty("RegionSchema", LinkText(page.RegionSchema)));
            result.Properties.Add(new PSNoteProperty("ComponentPresentations", DescribeCps(page.ComponentPresentations)));
            result.Properties.Add(new PSNoteProperty("Regions", DescribeRegions(page.Regions)));
            return result;
        }

        private static object[] DescribeCps(ICollection<ComponentPresentation>? cps) =>
            (cps ?? new List<ComponentPresentation>()).Select(cp =>
            {
                var o = new PSObject();
                o.Properties.Add(new PSNoteProperty("ComponentId", cp.Component?.IdRef));
                o.Properties.Add(new PSNoteProperty("ComponentTitle", cp.Component?.Title));
                o.Properties.Add(new PSNoteProperty("ComponentTemplateId", cp.ComponentTemplate?.IdRef));
                o.Properties.Add(new PSNoteProperty("ComponentTemplateTitle", cp.ComponentTemplate?.Title));
                return (object)o;
            }).ToArray();

        private static object[] DescribeRegions(ICollection<Region>? regions) =>
            (regions ?? new List<Region>()).Select(region =>
            {
                var o = new PSObject();
                o.Properties.Add(new PSNoteProperty("RegionName", region.RegionName));
                if (region is EmbeddedRegion embedded)
                {
                    o.Properties.Add(new PSNoteProperty("RegionSchema", LinkText(embedded.RegionSchema)));
                    o.Properties.Add(new PSNoteProperty("ComponentPresentations", DescribeCps(embedded.ComponentPresentations)));
                    o.Properties.Add(new PSNoteProperty("Regions", DescribeRegions(embedded.Regions)));
                }
                return (object)o;
            }).ToArray();

        private static string? LinkText(Link? link) => IsNull(link) ? null : string.IsNullOrEmpty(link!.Title) ? link.IdRef : $"{link.IdRef} [{link.Title}]";
    }
}
