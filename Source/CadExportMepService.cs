using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;

namespace HDTool
{
    /// <summary>
    /// Dịch vụ xuất bản vẽ sang AutoCAD DWG và tự động quy đổi Layer cho hệ thống MEP.
    /// Hỗ trợ thiết lập DWGExportOptions + ExportLayerTable (SystemType Modifier)
    /// kết hợp xử lý hậu kỳ chính xác màu sắc/layer qua AutoCAD Core Engine (accoreconsole.exe).
    /// </summary>
    public static class CadExportMepService
    {
        /// <summary>
        /// Đường dẫn lưu cấu hình quy đổi Layer mặc định của HDTOOL
        /// </summary>
        public static string GetDefaultConfigFilePath()
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Autodesk\Revit\Addins\HDTOOL");
            if (!Directory.Exists(folder))
            {
                try { Directory.CreateDirectory(folder); } catch { }
            }
            string test = Environment.GetEnvironmentVariable("HDTOOL_MEM_DIR"); // công cụ thử ngoài Revit không đè cấu hình thật
            if (!string.IsNullOrEmpty(test)) return Path.Combine(test, "mep_cad_layer_mapping.json");
            return Path.Combine(folder, "mep_cad_layer_mapping.json");
        }

        /// <summary>
        /// Tự động lưu bảng cấu hình Layer vào file mặc định để lần sau dùng tiếp
        /// </summary>
        public static bool AutoSaveDefaultConfig(IList<CadLayerMappingItem> mappings)
        {
            try
            {
                string path = GetDefaultConfigFilePath();
                CadExportMepSettings settings = new CadExportMepSettings();
                settings.PresetName = "CUSTOM_SAVED";
                if (mappings != null)
                {
                    CadExportMepSettings old = File.Exists(path) ? CadExportMepSettings.LoadFromFile(path) : null;
                    settings.LayerMappings = MergeSaved(old == null ? null : old.LayerMappings, mappings);
                }
                return settings.SaveToFile(path);
            }
            catch { return false; }
        }

        public const string CustomCategory = "Tùy chọn (Custom)";
        public static bool IsCustom(CadLayerMappingItem m) { return m.CategoryName == CustomCategory; }
        public static string KeyOf(CadLayerMappingItem m) { return Key(m.CategoryGroup, m.RevitSystemName); }
        private static string Key(MepCategoryGroup g, string sys) { return (g + "::" + (sys ?? "").Trim()).ToLowerInvariant(); }

        /// <summary>Bảng hiện tại thay phần trùng, hệ thống của các bản vẽ khác đã lưu từ trước vẫn giữ. Dòng tự thêm chỉ lấy theo bảng hiện tại.</summary>
        public static List<CadLayerMappingItem> MergeSaved(IList<CadLayerMappingItem> saved, IList<CadLayerMappingItem> current)
        {
            List<CadLayerMappingItem> l = new List<CadLayerMappingItem>(current);
            HashSet<string> have = new HashSet<string>();
            foreach (CadLayerMappingItem m in current) have.Add(KeyOf(m));
            if (saved != null) foreach (CadLayerMappingItem m in saved) if (!IsCustom(m) && have.Add(KeyOf(m))) l.Add(m);
            return l;
        }

        /// <summary>Áp mẫu TCVN hoặc AIA cho các hệ thống đang có trong bảng (không thêm, không bớt dòng).</summary>
        public static void ApplyPreset(IList<CadLayerMappingItem> rows, bool aia)
        {
            List<CadLayerMappingItem> std = aia ? GenerateAiaNcsPreset(null) : null;
            foreach (CadLayerMappingItem m in rows)
            {
                if (IsCustom(m)) continue;
                if (!aia) { AssignDefaultLayerAndColor(m, m.RevitSystemName, m.CategoryGroup); continue; }
                string u = SheetExportCadPdfService.RemoveDiacritics(m.RevitSystemName + " " + m.SystemClassification).ToUpperInvariant();
                string name = "*";
                if (m.CategoryGroup == MepCategoryGroup.Ducts) name = Has(u, "SUPPLY", "CAP") ? "Supply Air" : Has(u, "RETURN", "HOI") ? "Return Air" : Has(u, "EXHAUST", "THAI") ? "Exhaust Air" : "*";
                if (m.CategoryGroup == MepCategoryGroup.Pipes) name = Has(u, "HOT", "NONG") ? "Domestic Hot Water" : Has(u, "COLD", "LANH") ? "Domestic Cold Water" : Has(u, "STORM", "RAIN", "MUA") ? "Storm" : Has(u, "VENT", "THONG HOI") ? "Vent" : Has(u, "SANITARY", "WASTE", "THOAT", "THAI") ? "Sanitary" : "*";
                CadLayerMappingItem best = null;
                foreach (CadLayerMappingItem x in std)
                {
                    if (x.CategoryGroup != m.CategoryGroup || x.RevitSystemName != name) continue;
                    if (best == null || x.BuiltInCat == m.BuiltInCat) best = x;
                }
                if (best == null) continue; // AIA của HDTOOL chưa có mẫu cho nhóm Điện
                m.TargetCadLayerName = best.TargetCadLayerName; m.ColorNumber = best.ColorNumber; m.Linetype = best.Linetype; m.Lineweight = best.Lineweight;
            }
        }
        private static bool Has(string u, params string[] keys) { foreach (string k in keys) if ((" " + u).Contains(" " + k)) return true; return false; }

        /// <summary>
        /// Tự động nạp bảng cấu hình Layer đã lưu; nếu chưa có thì nạp cấu hình chuẩn TCVN
        /// </summary>
        public static List<CadLayerMappingItem> AutoLoadDefaultConfig(Document doc)
        {
            try
            {
                string path = GetDefaultConfigFilePath();
                if (File.Exists(path))
                {
                    CadExportMepSettings settings = CadExportMepSettings.LoadFromFile(path);
                    if (settings != null && settings.LayerMappings != null && settings.LayerMappings.Count > 0)
                    {
                        return settings.LayerMappings;
                    }
                }
            }
            catch { }

            return GenerateTcvnMepPreset(doc);
        }

        /// <summary>
        /// Thu thập toàn bộ danh sách MechanicalSystemType và PipingSystemType đang có trong dự án Revit
        /// </summary>
        public static void GetProjectMepSystems(
            Document doc,
            out List<string> ductSystems,
            out List<string> pipeSystems)
        {
            ductSystems = new List<string>();
            pipeSystems = new List<string>();

            if (doc == null) return;

            // 1. Thu thập MechanicalSystemType (Duct Systems)
            try
            {
                FilteredElementCollector ductCol = new FilteredElementCollector(doc)
                    .OfClass(typeof(MechanicalSystemType));

                foreach (Element e in ductCol)
                {
                    MechanicalSystemType mst = e as MechanicalSystemType;
                    if (mst != null && !string.IsNullOrEmpty(mst.Name))
                    {
                        if (!ductSystems.Contains(mst.Name))
                        {
                            ductSystems.Add(mst.Name);
                        }
                    }
                }
            }
            catch { }

            // 2. Thu thập PipingSystemType (Pipe Systems)
            try
            {
                FilteredElementCollector pipeCol = new FilteredElementCollector(doc)
                    .OfClass(typeof(PipingSystemType));

                foreach (Element e in pipeCol)
                {
                    PipingSystemType pst = e as PipingSystemType;
                    if (pst != null && !string.IsNullOrEmpty(pst.Name))
                    {
                        if (!pipeSystems.Contains(pst.Name))
                        {
                            pipeSystems.Add(pst.Name);
                        }
                    }
                }
            }
            catch { }

            ductSystems.Sort(StringComparer.OrdinalIgnoreCase);
            pipeSystems.Sort(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Tự động quét và nhận diện các hệ thống MEP thực tế ĐANG TỒN TẠI VÀ ĐANG HIỂN THỊ trong các View/Sheet cần xuất.
        /// Theo chỉ đạo của Sếp Hồ: "phần mềm phải tự nhận diện được view đó có hệ thống gì các hệ thống đã bị ẩn rồi thì sẽ không nhắc đến".
        /// Loại bỏ triệt để các hệ thống bị ẩn (Hide Elements in View, View Filter ẩn, Category ẩn).
        /// Tự động đối chiếu với cấu hình đã lưu để giữ nguyên tên Layer CAD và mã màu ACI mà người dùng đã thiết lập.
        /// </summary>
        public static List<CadLayerMappingItem> ScanVisibleMepSystemsInViews(
            Document doc,
            IList<ElementId> viewOrSheetIds,
            IList<CadLayerMappingItem> existingSavedMappings = null)
        {
            List<CadLayerMappingItem> result = new List<CadLayerMappingItem>();
            if (doc == null) return result;

            // 1. Xác định danh sách các View thực tế cần quét
            List<View> viewsToScan = ViewsOf(doc, viewOrSheetIds);
            if (viewsToScan.Count == 0) return result;

            // 2. Nạp từ điển các thiết lập đã lưu (nếu có)
            Dictionary<string, CadLayerMappingItem> savedMap = new Dictionary<string, CadLayerMappingItem>(StringComparer.OrdinalIgnoreCase);
            if (existingSavedMappings == null || existingSavedMappings.Count == 0)
            {
                existingSavedMappings = AutoLoadDefaultConfig(doc);
            }
            if (existingSavedMappings != null)
            {
                for (int i = 0; i < existingSavedMappings.Count; i++)
                {
                    CadLayerMappingItem sm = existingSavedMappings[i];
                    string key1 = (sm.CategoryGroup.ToString() + "::" + (sm.RevitSystemName ?? "")).ToLowerInvariant();
                    if (!savedMap.ContainsKey(key1)) savedMap[key1] = sm;

                    string key2 = (sm.RevitSystemName ?? "").ToLowerInvariant();
                    if (!savedMap.ContainsKey(key2)) savedMap[key2] = sm;
                }
            }

            // 3. Quét các phần tử MEP VISIBLE trong từng View
            Dictionary<string, CadLayerMappingItem> detectedMap = new Dictionary<string, CadLayerMappingItem>(StringComparer.OrdinalIgnoreCase);

            ElementMulticategoryFilter catFilter = new ElementMulticategoryFilter(MepCats);

            for (int vIdx = 0; vIdx < viewsToScan.Count; vIdx++)
            {
                View view = viewsToScan[vIdx];
                if (view == null) continue;

                // Lấy các Filter đang BỊ TẮT VISIBILITY trong View này
                List<ElementFilter> hiddenFilters = new List<ElementFilter>();
                try
                {
                    ICollection<ElementId> fIds = view.GetFilters();
                    if (fIds != null)
                    {
                        foreach (ElementId fid in fIds)
                        {
                            if (!view.GetFilterVisibility(fid))
                            {
                                ParameterFilterElement fe = doc.GetElement(fid) as ParameterFilterElement;
                                if (fe != null)
                                {
                                    ElementFilter ef = fe.GetElementFilter();
                                    if (ef != null) hiddenFilters.Add(ef);
                                }
                            }
                        }
                    }
                }
                catch { }

                FilteredElementCollector col = null;
                try
                {
                    col = new FilteredElementCollector(doc, view.Id)
                        .WherePasses(catFilter)
                        .WhereElementIsNotElementType();
                }
                catch
                {
                    continue;
                }

                foreach (Element elem in col)
                {
                    if (elem == null || elem.Category == null) continue;

                    // A. Kiểm tra nếu Category bị ẩn trong View
                    try
                    {
                        if (view.CanCategoryBeHidden(elem.Category.Id) && view.GetCategoryHidden(elem.Category.Id))
                        {
                            continue;
                        }
                    }
                    catch { }

                    // B. Kiểm tra nếu phần tử bị ẩn thủ công trong View
                    try
                    {
                        if (elem.CanBeHidden(view) && elem.IsHidden(view))
                        {
                            continue;
                        }
                    }
                    catch { }

                    // C. Kiểm tra nếu phần tử thỏa mãn View Filter bị tắt Visibility
                    bool isHiddenByFilter = false;
                    for (int f = 0; f < hiddenFilters.Count; f++)
                    {
                        try
                        {
                            if (hiddenFilters[f].PassesFilter(elem))
                            {
                                isHiddenByFilter = true;
                                break;
                            }
                        }
                        catch { }
                    }
                    if (isHiddenByFilter) continue;

                    // D. Xác định Group, Category và System Name
                    MepCategoryGroup group; string catName, sysName; BuiltInCategory bic;
                    if (!Classify(doc, elem, out group, out catName, out bic, out sysName)) continue;

                    string mapKey = string.Format("{0}::{1}", group, sysName.Trim().ToLowerInvariant());
                    if (!detectedMap.ContainsKey(mapKey))
                    {
                        // Kiểm tra cấu hình đã lưu
                        CadLayerMappingItem match = null;
                        if (savedMap.ContainsKey(mapKey)) match = savedMap[mapKey];
                        else if (savedMap.ContainsKey(sysName.Trim().ToLowerInvariant())) match = savedMap[sysName.Trim().ToLowerInvariant()];

                        CadLayerMappingItem item = new CadLayerMappingItem();
                        item.IsEnabled = true;
                        item.CategoryGroup = group;
                        item.CategoryName = catName;
                        item.BuiltInCat = bic;
                        item.RevitSystemName = sysName.Trim();
                        if (group == MepCategoryGroup.Ducts || group == MepCategoryGroup.Pipes)
                        {
                            try { Parameter pc = elem.get_Parameter(BuiltInParameter.RBS_SYSTEM_CLASSIFICATION_PARAM); if (pc != null && pc.HasValue) item.SystemClassification = pc.AsString() ?? ""; } catch { }
                        }

                        if (match != null)
                        {
                            item.TargetCadLayerName = match.TargetCadLayerName;
                            item.ColorNumber = match.ColorNumber;
                            item.Linetype = match.Linetype;
                            item.Lineweight = match.Lineweight;
                            item.IsEnabled = match.IsEnabled;
                        }
                        else
                        {
                            AssignDefaultLayerAndColor(item, sysName, group);
                        }

                        detectedMap[mapKey] = item;
                    }
                }
            }

            // Chuyển sang List và sắp xếp theo nhóm
            foreach (var kv in detectedMap)
            {
                result.Add(kv.Value);
            }

            result.Sort((a, b) =>
            {
                int grpComp = a.CategoryGroup.CompareTo(b.CategoryGroup);
                if (grpComp != 0) return grpComp;
                return string.Compare(a.RevitSystemName, b.RevitSystemName, StringComparison.OrdinalIgnoreCase);
            });

            return result;
        }

        /// <summary>Các loại đối tượng cơ điện được quy đổi layer: ống, phụ kiện, van, miệng gió, đầu phun, bảo ôn, máng cáp, ống luồn dây, thiết bị.</summary>
        private static readonly List<BuiltInCategory> MepCats = new List<BuiltInCategory>
        {
            BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_FlexDuctCurves, BuiltInCategory.OST_DuctFitting, BuiltInCategory.OST_DuctAccessory, BuiltInCategory.OST_DuctTerminal, BuiltInCategory.OST_DuctInsulations, BuiltInCategory.OST_DuctLinings,
            BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_FlexPipeCurves, BuiltInCategory.OST_PipeFitting, BuiltInCategory.OST_PipeAccessory, BuiltInCategory.OST_PipeInsulations, BuiltInCategory.OST_Sprinklers,
            BuiltInCategory.OST_MechanicalEquipment, BuiltInCategory.OST_CableTray, BuiltInCategory.OST_CableTrayFitting, BuiltInCategory.OST_Conduit, BuiltInCategory.OST_ConduitFitting
        };

        /// <summary>Các khung nhìn cần quét: sheet thì lấy các khung nhìn đặt trên đó, không chọn gì thì lấy khung nhìn đang mở.</summary>
        private static List<View> ViewsOf(Document doc, IList<ElementId> ids)
        {
            List<View> l = new List<View>();
            if (ids != null) foreach (ElementId id in ids)
            {
                Element e = doc.GetElement(id); ViewSheet s = e as ViewSheet; List<Element> vs = new List<Element>();
                if (s != null) { try { foreach (ElementId p in s.GetAllPlacedViews()) vs.Add(doc.GetElement(p)); } catch { } } else vs.Add(e);
                foreach (Element x in vs) { View v = x as View; if (v != null && !v.IsTemplate && !l.Exists(delegate(View o) { return o.Id == v.Id; })) l.Add(v); }
            }
            if (l.Count == 0 && doc.ActiveView != null && !doc.ActiveView.IsTemplate) l.Add(doc.ActiveView);
            return l;
        }

        /// <summary>Đối tượng thuộc nhóm nào, hệ thống nào. Phụ kiện, van, bảo ôn nằm trong hệ thống thì mang đúng tên hệ thống đó, cùng một dòng với ống.</summary>
        private static bool Classify(Document doc, Element elem, out MepCategoryGroup group, out string catName, out BuiltInCategory bic, out string sysName)
        {
            group = MepCategoryGroup.Ducts; catName = "Ống Gió (Ducts)"; bic = BuiltInCategory.OST_DuctCurves; sysName = null;
            if (elem == null || elem.Category == null) return false;
            InsulationLiningBase ins = elem as InsulationLiningBase;
            if (ins != null) { Element host = doc.GetElement(ins.HostElementId); return host != null && !(host is InsulationLiningBase) && Classify(doc, host, out group, out catName, out bic, out sysName); }
            bic = (BuiltInCategory)(int)elem.Category.Id.Value;
            string none = null;
            switch (bic)
            {
                case BuiltInCategory.OST_DuctCurves: case BuiltInCategory.OST_FlexDuctCurves: bic = BuiltInCategory.OST_DuctCurves; break;
                case BuiltInCategory.OST_DuctFitting: catName = "Phụ Kiện Gió (Fittings)"; none = "Phụ Kiện Ống Gió (Fittings)"; break;
                case BuiltInCategory.OST_DuctAccessory: catName = "Van Gió (Accessories)"; none = "Van Gió (Duct Accessories)"; break;
                case BuiltInCategory.OST_DuctTerminal: catName = "Miệng Gió (Air Terminals)"; none = "Miệng Gió (Air Terminals)"; break;
                case BuiltInCategory.OST_PipeCurves: case BuiltInCategory.OST_FlexPipeCurves: group = MepCategoryGroup.Pipes; catName = "Ống Nước (Pipes)"; bic = BuiltInCategory.OST_PipeCurves; break;
                case BuiltInCategory.OST_PipeFitting: group = MepCategoryGroup.Pipes; catName = "Phụ Kiện Nước (Fittings)"; none = "Phụ Kiện Ống Nước (Fittings)"; break;
                case BuiltInCategory.OST_PipeAccessory: group = MepCategoryGroup.Pipes; catName = "Van Nước (Accessories)"; none = "Van Nước (Pipe Accessories)"; break;
                case BuiltInCategory.OST_Sprinklers: group = MepCategoryGroup.Pipes; catName = "Đầu Phun (Sprinklers)"; none = "Đầu Phun (Sprinklers)"; break;
                case BuiltInCategory.OST_MechanicalEquipment: group = MepCategoryGroup.Equipment; catName = "Thiết Bị Cơ Điện"; sysName = "Thiết Bị Cơ Điện (Equipment)"; return true;
                case BuiltInCategory.OST_CableTray: case BuiltInCategory.OST_CableTrayFitting: group = MepCategoryGroup.Electrical; catName = "Máng Cáp (Cable Tray)"; bic = BuiltInCategory.OST_CableTray; sysName = catName; return true;
                case BuiltInCategory.OST_Conduit: case BuiltInCategory.OST_ConduitFitting: group = MepCategoryGroup.Electrical; catName = "Ống Luồn Dây (Conduit)"; bic = BuiltInCategory.OST_Conduit; sysName = catName; return true;
                default: return false;
            }
            BuiltInParameter bip = group == MepCategoryGroup.Ducts ? BuiltInParameter.RBS_DUCT_SYSTEM_TYPE_PARAM : BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM;
            sysName = GetSystemTypeName(doc, elem, bip);
            if (NoSystem(sysName)) { string n = NearSystem(doc, elem, bip); if (n != null) sysName = n; }
            if (string.IsNullOrEmpty(sysName)) sysName = none ?? catName;
            return true;
        }

        private static bool NoSystem(string s) { return string.IsNullOrEmpty(s) || s.Trim().Equals("Undefined", StringComparison.OrdinalIgnoreCase); }

        /// <summary>Phụ kiện Revit chưa ghi hệ thống: lần theo đầu nối tới ống gần nhất đã có hệ thống (không đi xuyên qua thiết bị).</summary>
        private static string NearSystem(Document doc, Element elem, BuiltInParameter bip)
        {
            try
            {
                HashSet<ElementId> seen = new HashSet<ElementId>(); Queue<Element> q = new Queue<Element>(); q.Enqueue(elem); seen.Add(elem.Id);
                while (q.Count > 0 && seen.Count < 60)
                {
                    Element e = q.Dequeue(); FamilyInstance fi = e as FamilyInstance; MEPCurve mc = e as MEPCurve;
                    ConnectorManager cm = mc != null ? mc.ConnectorManager : fi != null && fi.MEPModel != null ? fi.MEPModel.ConnectorManager : null;
                    if (cm == null) continue;
                    foreach (Connector c in cm.Connectors)
                    {
                        if (c.ConnectorType == ConnectorType.Logical) continue;
                        foreach (Connector o in c.AllRefs)
                        {
                            Element w = o.ConnectorType == ConnectorType.Logical ? null : o.Owner;
                            if (w == null || w is MEPSystem || w.Category == null || w.Category.Id.Value == (int)BuiltInCategory.OST_MechanicalEquipment || !seen.Add(w.Id)) continue;
                            string s = GetSystemTypeName(doc, w, bip);
                            if (!NoSystem(s)) return s;
                            q.Enqueue(w);
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        /// <summary>ID đối tượng thuộc dòng nào của bảng. Revit ghi ID vào từng nét trong DWG nên CadLayerRemap nhận đúng hệ thống mà không phải đoán theo tên layer.</summary>
        public static Dictionary<long, CadOwner> Owners(Document doc, IList<ElementId> ids)
        {
            Dictionary<long, CadOwner> r = new Dictionary<long, CadOwner>();
            ElementMulticategoryFilter f = new ElementMulticategoryFilter(MepCats);
            foreach (View v in ViewsOf(doc, ids))
            {
                List<Element> l = new List<Element>();
                try { l.AddRange(new FilteredElementCollector(doc, v.Id).WherePasses(f).WhereElementIsNotElementType()); } catch { continue; }
                foreach (Element e in l)
                {
                    if (r.ContainsKey(e.Id.Value)) continue;
                    MepCategoryGroup g; string cat, sys; BuiltInCategory b;
                    try { if (!Classify(doc, e, out g, out cat, out b, out sys)) continue; } catch { continue; }
                    CadOwner o = new CadOwner { Key = Key(g, sys), Cat = e.Category.Id.Value };
                    r[e.Id.Value] = o;
                    // Mặt bích, tay van... là family lồng bên trong phụ kiện: đi theo phụ kiện
                    Queue<Element> q = new Queue<Element>(); q.Enqueue(e);
                    while (q.Count > 0)
                    {
                        FamilyInstance fi = q.Dequeue() as FamilyInstance; if (fi == null) continue;
                        foreach (ElementId sid in fi.GetSubComponentIds()) { Element s = doc.GetElement(sid); if (s == null || s.Category == null || r.ContainsKey(sid.Value)) continue; r[sid.Value] = new CadOwner { Key = o.Key, Cat = s.Category.Id.Value }; q.Enqueue(s); }
                    }
                }
            }
            return r;
        }

        private static string GetSystemTypeName(Document doc, Element elem, BuiltInParameter bip)
        {
            try
            {
                Parameter p = elem.get_Parameter(bip);
                if (p != null && p.HasValue)
                {
                    string s = p.AsValueString();
                    if (!string.IsNullOrEmpty(s)) return s;

                    ElementId tid = p.AsElementId();
                    if (tid != null && tid != ElementId.InvalidElementId)
                    {
                        Element te = doc.GetElement(tid);
                        if (te != null && !string.IsNullOrEmpty(te.Name)) return te.Name;
                    }
                }

                // Thử RBS_SYSTEM_NAME_PARAM
                Parameter pName = elem.get_Parameter(BuiltInParameter.RBS_SYSTEM_NAME_PARAM);
                if (pName != null && pName.HasValue)
                {
                    string s = pName.AsString();
                    if (!string.IsNullOrEmpty(s))
                    {
                        int comma = s.IndexOf(',');
                        if (comma > 0) s = s.Substring(0, comma);
                        return s.Trim();
                    }
                }
            }
            catch { }
            return null;
        }

        private static void AssignDefaultLayerAndColor(CadLayerMappingItem item, string sysName, MepCategoryGroup group)
        {
            string upper = sysName.ToUpperInvariant();
            string suffix = SanitizeLayerSuffix(sysName);
            item.Linetype = "Continuous";
            item.Lineweight = 35;

            if (group == MepCategoryGroup.Ducts)
            {
                if (upper.Contains("CẤP") || upper.Contains("SUPPLY") || upper.Contains("CAP") || upper.Contains("SA"))
                {
                    item.ColorNumber = 4; // Cyan
                    item.TargetCadLayerName = "M-DUCT-CAPGIO";
                }
                else if (upper.Contains("HỒI") || upper.Contains("RETURN") || upper.Contains("HOI") || upper.Contains("RA"))
                {
                    item.ColorNumber = 6; // Magenta
                    item.TargetCadLayerName = "M-DUCT-HOIGIO";
                }
                else if (upper.Contains("THẢI") || upper.Contains("EXHAUST") || upper.Contains("THAI") || upper.Contains("EA"))
                {
                    item.ColorNumber = 1; // Red
                    item.TargetCadLayerName = "M-DUCT-THAIGIO";
                }
                else if (upper.Contains("TƯƠI") || upper.Contains("OUTDOOR") || upper.Contains("FRESH") || upper.Contains("OA"))
                {
                    item.ColorNumber = 2; // Yellow
                    item.TargetCadLayerName = "M-DUCT-GIONGOAI";
                }
                else if (upper.Contains("KHÓI") || upper.Contains("SMOKE") || upper.Contains("KHOI"))
                {
                    item.ColorNumber = 1; // Red
                    item.TargetCadLayerName = "M-DUCT-HUTKHOI";
                }
                else if (upper.Contains("ÁP") || upper.Contains("PRESSUR") || upper.Contains("AP"))
                {
                    item.ColorNumber = 5; // Blue
                    item.TargetCadLayerName = "M-DUCT-TANGAP";
                }
                else if (upper.Contains("FITTING") || upper.Contains("PHỤ KIỆN"))
                {
                    item.ColorNumber = 7;
                    item.TargetCadLayerName = "M-DUCT-FITTING";
                    item.Lineweight = 25;
                }
                else if (upper.Contains("TERMINAL") || upper.Contains("MIỆNG") || upper.Contains("GRILLE"))
                {
                    item.ColorNumber = 3;
                    item.TargetCadLayerName = "M-DUCT-GRILLE";
                    item.Lineweight = 25;
                }
                else if (upper.Contains("ACCESSORY") || upper.Contains("VAN"))
                {
                    item.ColorNumber = 1;
                    item.TargetCadLayerName = "M-DUCT-DAMPER";
                    item.Lineweight = 25;
                }
                else
                {
                    item.ColorNumber = 7;
                    item.TargetCadLayerName = "M-DUCT-" + suffix;
                }
            }
            else if (group == MepCategoryGroup.Pipes)
            {
                if (upper.Contains("LẠNH") || upper.Contains("COLD") || upper.Contains("LANH") || upper.Contains("CW") || upper.Contains("CẤP"))
                {
                    item.ColorNumber = 5; // Blue
                    item.TargetCadLayerName = "P-PIPE-CAPNUOC";
                }
                else if (upper.Contains("NÓNG") || upper.Contains("HOT") || upper.Contains("NONG") || upper.Contains("HW"))
                {
                    item.ColorNumber = 1; // Red
                    item.TargetCadLayerName = "P-PIPE-NUOCNONG";
                }
                else if (upper.Contains("THẢI") || upper.Contains("SANITARY") || upper.Contains("THOAT") || upper.Contains("WASTE"))
                {
                    item.ColorNumber = 30; // Orange
                    item.TargetCadLayerName = "P-PIPE-THOATNUOC";
                }
                else if (upper.Contains("MƯA") || upper.Contains("RAIN") || upper.Contains("STORM") || upper.Contains("MUA"))
                {
                    item.ColorNumber = 140; // Sky Blue
                    item.TargetCadLayerName = "P-PIPE-THOATMUA";
                }
                else if (upper.Contains("CHỮA CHÁY") || upper.Contains("FIRE") || upper.Contains("SPRINKLER") || upper.Contains("PCCC"))
                {
                    item.ColorNumber = 1; // Red
                    item.TargetCadLayerName = "P-PIPE-CHUACHAY";
                }
                else
                {
                    item.ColorNumber = 7;
                    item.TargetCadLayerName = "P-PIPE-" + suffix;
                }
            }
            else if (group == MepCategoryGroup.Equipment)
            {
                item.ColorNumber = 2; // Yellow
                item.TargetCadLayerName = "M-EQUIP";
            }
            else if (group == MepCategoryGroup.Electrical)
            {
                if (upper.Contains("TRAY") || upper.Contains("MÁNG"))
                {
                    item.ColorNumber = 2; // Yellow
                    item.TargetCadLayerName = "E-CABLE-TRAY";
                }
                else
                {
                    item.ColorNumber = 8; // Gray
                    item.TargetCadLayerName = "E-CONDUIT";
                }
            }
        }

        /// <summary>
        /// Tạo cấu hình bảng quy đổi Layer mặc định theo tiêu chuẩn TCVN MEP (Việt Nam)
        /// </summary>
        public static List<CadLayerMappingItem> GenerateTcvnMepPreset(Document doc)
        {
            List<CadLayerMappingItem> list = new List<CadLayerMappingItem>();

            List<string> projectDuctSystems;
            List<string> projectPipeSystems;
            GetProjectMepSystems(doc, out projectDuctSystems, out projectPipeSystems);

            // 1. NHÓM ỐNG GIÓ (DUCTS)
            List<string> defaultDuctSystems = new List<string>(new string[]
            {
                "Cấp gió", "Supply Air", "Hồi gió", "Return Air",
                "Thải gió", "Exhaust Air", "Gió tươi", "Outdoor Air",
                "Hút khói", "Smoke Exhaust", "Tăng áp", "Pressurization"
            });

            for (int i = 0; i < projectDuctSystems.Count; i++)
            {
                string s = projectDuctSystems[i];
                if (!defaultDuctSystems.Contains(s))
                {
                    defaultDuctSystems.Add(s);
                }
            }

            for (int i = 0; i < defaultDuctSystems.Count; i++)
            {
                string sys = defaultDuctSystems[i];
                int col = 7;
                string layer = "M-DUCT-" + SanitizeLayerSuffix(sys);
                string upper = sys.ToUpperInvariant();

                if (upper.Contains("CẤP") || upper.Contains("SUPPLY") || upper.Contains("CAP") || upper.Contains("SA"))
                {
                    col = 4; // Cyan
                    layer = "M-DUCT-CAPGIO";
                }
                else if (upper.Contains("HỒI") || upper.Contains("RETURN") || upper.Contains("HOI") || upper.Contains("RA"))
                {
                    col = 6; // Magenta
                    layer = "M-DUCT-HOIGIO";
                }
                else if (upper.Contains("THẢI") || upper.Contains("EXHAUST") || upper.Contains("THAI") || upper.Contains("EA"))
                {
                    col = 1; // Red
                    layer = "M-DUCT-THAIGIO";
                }
                else if (upper.Contains("TƯƠI") || upper.Contains("OUTDOOR") || upper.Contains("FRESH") || upper.Contains("OA"))
                {
                    col = 2; // Yellow
                    layer = "M-DUCT-GIONGOAI";
                }
                else if (upper.Contains("KHÓI") || upper.Contains("SMOKE") || upper.Contains("KHOI"))
                {
                    col = 1; // Red / Index 1
                    layer = "M-DUCT-HUTKHOI";
                }
                else if (upper.Contains("ÁP") || upper.Contains("PRESSUR") || upper.Contains("AP"))
                {
                    col = 5; // Blue
                    layer = "M-DUCT-TANGAP";
                }

                list.Add(new CadLayerMappingItem(
                    MepCategoryGroup.Ducts,
                    "Ống gió (Ducts)",
                    BuiltInCategory.OST_DuctCurves,
                    sys,
                    layer,
                    col,
                    "Continuous",
                    35,
                    "HVAC"
                ));
            }

            // Phụ kiện & Thiết bị đầu cuối ống gió
            list.Add(new CadLayerMappingItem(
                MepCategoryGroup.Ducts,
                "Phụ kiện ống gió (Duct Fittings)",
                BuiltInCategory.OST_DuctFitting,
                "*",
                "M-DUCT-FITTING",
                7,
                "Continuous",
                25,
                "HVAC"
            ));

            list.Add(new CadLayerMappingItem(
                MepCategoryGroup.Ducts,
                "Miệng gió (Air Terminals)",
                BuiltInCategory.OST_DuctTerminal,
                "*",
                "M-DUCT-GRILLE",
                3,
                "Continuous",
                25,
                "HVAC"
            ));

            list.Add(new CadLayerMappingItem(
                MepCategoryGroup.Ducts,
                "Van gió (Duct Accessories)",
                BuiltInCategory.OST_DuctAccessory,
                "*",
                "M-DUCT-DAMPER",
                1,
                "Continuous",
                25,
                "HVAC"
            ));

            // 2. NHÓM ỐNG NƯỚC & CẤP THOÁT NƯỚC (PIPING / PLUMBING)
            List<string> defaultPipeSystems = new List<string>(new string[]
            {
                "Cấp nước lạnh", "Domestic Cold Water", "Cấp nước nóng", "Domestic Hot Water",
                "Thoát nước thải", "Sanitary", "Thoát nước mưa", "Storm",
                "Thông hơi", "Vent", "Nước ngưng", "Condensate Drain",
                "Chữa cháy", "Fire Protection Wet"
            });

            for (int i = 0; i < projectPipeSystems.Count; i++)
            {
                string s = projectPipeSystems[i];
                if (!defaultPipeSystems.Contains(s))
                {
                    defaultPipeSystems.Add(s);
                }
            }

            for (int i = 0; i < defaultPipeSystems.Count; i++)
            {
                string sys = defaultPipeSystems[i];
                int col = 7;
                string layer = "P-PIPE-" + SanitizeLayerSuffix(sys);
                string lt = "Continuous";
                int lw = 35;
                string upper = sys.ToUpperInvariant();

                if (upper.Contains("LẠNH") || upper.Contains("COLD") || upper.Contains("LANH") || upper.Contains("CW"))
                {
                    col = 5; // Blue
                    layer = "P-PIPE-CAPNUOC";
                }
                else if (upper.Contains("NÓNG") || upper.Contains("HOT") || upper.Contains("NONG") || upper.Contains("HW"))
                {
                    col = 1; // Red
                    layer = "P-PIPE-NUOCNONG";
                }
                else if (upper.Contains("THẢI") || upper.Contains("SANITARY") || upper.Contains("THOAT") || upper.Contains("WASTE"))
                {
                    col = 30; // Orange/Brown
                    layer = "P-PIPE-THOATNUOC";
                }
                else if (upper.Contains("MƯA") || upper.Contains("STORM") || upper.Contains("MUA"))
                {
                    col = 4; // Cyan
                    layer = "P-PIPE-THOATNUOCMUA";
                }
                else if (upper.Contains("HƠI") || upper.Contains("VENT") || upper.Contains("HOI"))
                {
                    col = 8; // Gray
                    layer = "P-PIPE-THONGHOI";
                    lt = "DASHED";
                    lw = 25;
                }
                else if (upper.Contains("NGƯNG") || upper.Contains("CONDENSATE") || upper.Contains("NGUNG"))
                {
                    col = 140; // Sky Blue
                    layer = "P-PIPE-NUOCNGUNG";
                    lw = 25;
                }
                else if (upper.Contains("CHỮA CHÁY") || upper.Contains("FIRE") || upper.Contains("CHUA CHAY") || upper.Contains("FP"))
                {
                    col = 1; // Red
                    layer = "FP-PIPE-CHUACHAY";
                    lw = 50;
                }

                list.Add(new CadLayerMappingItem(
                    MepCategoryGroup.Pipes,
                    "Ống nước (Pipes)",
                    BuiltInCategory.OST_PipeCurves,
                    sys,
                    layer,
                    col,
                    lt,
                    lw,
                    "Plumbing"
                ));
            }

            list.Add(new CadLayerMappingItem(
                MepCategoryGroup.Pipes,
                "Phụ kiện ống nước (Pipe Fittings)",
                BuiltInCategory.OST_PipeFitting,
                "*",
                "P-PIPE-FITTING",
                7,
                "Continuous",
                25,
                "Plumbing"
            ));

            list.Add(new CadLayerMappingItem(
                MepCategoryGroup.Pipes,
                "Van & Phụ kiện đường ống (Pipe Accessories)",
                BuiltInCategory.OST_PipeAccessory,
                "*",
                "P-PIPE-VALVE",
                2,
                "Continuous",
                25,
                "Plumbing"
            ));

            list.Add(new CadLayerMappingItem(
                MepCategoryGroup.Pipes,
                "Thiết bị vệ sinh (Plumbing Fixtures)",
                BuiltInCategory.OST_PlumbingFixtures,
                "*",
                "P-PLUMB-FIXTURE",
                7,
                "Continuous",
                25,
                "Plumbing"
            ));

            // 3. NHÓM THIẾT BỊ CƠ ĐIỆN & PCCC (EQUIPMENT)
            list.Add(new CadLayerMappingItem(
                MepCategoryGroup.Equipment,
                "Thiết bị cơ điện (Mechanical Equipment)",
                BuiltInCategory.OST_MechanicalEquipment,
                "*",
                "M-MECH-EQUIP",
                2,
                "Continuous",
                35,
                "Mechanical"
            ));

            list.Add(new CadLayerMappingItem(
                MepCategoryGroup.Equipment,
                "Đầu phun Sprinkler (Sprinklers)",
                BuiltInCategory.OST_Sprinklers,
                "*",
                "FP-SPRN-HEAD",
                1,
                "Continuous",
                25,
                "FireProtection"
            ));

            return list;
        }

        /// <summary>
        /// Tạo cấu hình bảng quy đổi Layer theo chuẩn quốc tế AIA / NCS
        /// </summary>
        public static List<CadLayerMappingItem> GenerateAiaNcsPreset(Document doc)
        {
            List<CadLayerMappingItem> list = new List<CadLayerMappingItem>();

            // Ducts (AIA standard: M-DUCT-SUPP, M-DUCT-RETN, M-DUCT-EXHS...)
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Ducts, "Ống gió (Ducts)", BuiltInCategory.OST_DuctCurves, "Supply Air", "M-DUCT-SUPP", 4, "Continuous", 35, "HVAC"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Ducts, "Ống gió (Ducts)", BuiltInCategory.OST_DuctCurves, "Return Air", "M-DUCT-RETN", 6, "Continuous", 35, "HVAC"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Ducts, "Ống gió (Ducts)", BuiltInCategory.OST_DuctCurves, "Exhaust Air", "M-DUCT-EXHS", 1, "Continuous", 35, "HVAC"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Ducts, "Ống gió (Ducts)", BuiltInCategory.OST_DuctCurves, "*", "M-DUCT-OTHR", 2, "Continuous", 35, "HVAC"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Ducts, "Phụ kiện ống gió (Duct Fittings)", BuiltInCategory.OST_DuctFitting, "*", "M-DUCT-FITT", 7, "Continuous", 25, "HVAC"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Ducts, "Miệng gió (Air Terminals)", BuiltInCategory.OST_DuctTerminal, "*", "M-DUCT-DIFF", 3, "Continuous", 25, "HVAC"));

            // Pipes (AIA standard: P-DOMW-CWTR, P-DOMW-HWTR, P-SANR-PIPE, P-STRM-PIPE...)
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Pipes, "Ống nước (Pipes)", BuiltInCategory.OST_PipeCurves, "Domestic Cold Water", "P-DOMW-CWTR", 5, "Continuous", 35, "Plumbing"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Pipes, "Ống nước (Pipes)", BuiltInCategory.OST_PipeCurves, "Domestic Hot Water", "P-DOMW-HWTR", 1, "Continuous", 35, "Plumbing"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Pipes, "Ống nước (Pipes)", BuiltInCategory.OST_PipeCurves, "Sanitary", "P-SANR-PIPE", 30, "Continuous", 35, "Plumbing"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Pipes, "Ống nước (Pipes)", BuiltInCategory.OST_PipeCurves, "Storm", "P-STRM-PIPE", 4, "Continuous", 35, "Plumbing"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Pipes, "Ống nước (Pipes)", BuiltInCategory.OST_PipeCurves, "Vent", "P-VENT-PIPE", 8, "DASHED", 25, "Plumbing"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Pipes, "Ống nước (Pipes)", BuiltInCategory.OST_PipeCurves, "*", "P-PIPE-OTHR", 7, "Continuous", 35, "Plumbing"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Pipes, "Phụ kiện ống nước (Pipe Fittings)", BuiltInCategory.OST_PipeFitting, "*", "P-PIPE-FITT", 7, "Continuous", 25, "Plumbing"));

            // Equipment
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Equipment, "Thiết bị cơ điện (Mechanical Equipment)", BuiltInCategory.OST_MechanicalEquipment, "*", "M-EQPM", 2, "Continuous", 35, "Mechanical"));
            list.Add(new CadLayerMappingItem(MepCategoryGroup.Equipment, "Đầu phun Sprinkler (Sprinklers)", BuiltInCategory.OST_Sprinklers, "*", "F-SPRN", 1, "Continuous", 25, "FireProtection"));

            return list;
        }

        private static string SanitizeLayerSuffix(string text)
        {
            if (string.IsNullOrEmpty(text)) return "SYS";
            string clean = SheetExportCadPdfService.RemoveDiacritics(text).ToUpperInvariant();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < clean.Length; i++)
            {
                char c = clean[i];
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                }
                else if (c == ' ' || c == '_' || c == '-')
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != '_')
                    {
                        sb.Append('_');
                    }
                }
            }
            string res = sb.ToString().Trim('_');
            if (string.IsNullOrEmpty(res)) return "SYS";
            if (res.Length > 20) res = res.Substring(0, 20).Trim('_');
            return res;
        }

        /// <summary>
        /// Cấu hình DWGExportOptions và thiết lập ExportLayerTable kèm ModifierType.SystemType
        /// để Revit tự động chia tách các hệ thống MEP thành các Layer riêng biệt khi xuất
        /// </summary>
        public static DWGExportOptions BuildDwgExportOptions(
            Document doc,
            CadExportMepSettings settings)
        {
            DWGExportOptions dwgOpt = null;

            // 1. Thử lấy từ Active Predefined Setup trong Document Revit
            if (doc != null)
            {
                try
                {
                    ExportDWGSettings activeSettings = ExportDWGSettings.GetActivePredefinedSettings(doc);
                    if (activeSettings != null)
                    {
                        dwgOpt = activeSettings.GetDWGExportOptions();
                    }
                }
                catch { }

                if (dwgOpt == null)
                {
                    try
                    {
                        IList<string> setupNames = ExportDWGSettings.ListNames(doc);
                        if (setupNames != null && setupNames.Count > 0)
                        {
                            dwgOpt = DWGExportOptions.GetPredefinedOptions(doc, setupNames[0]);
                        }
                    }
                    catch { }
                }
            }

            if (dwgOpt == null)
            {
                dwgOpt = new DWGExportOptions();
            }

            dwgOpt.MergedViews = settings.MergedViews;
            dwgOpt.FileVersion = settings.CadVersion;
            dwgOpt.TargetUnit = settings.TargetUnit;
            dwgOpt.Colors = ExportColorMode.IndexColors;

            // 2. Tinh chỉnh ExportLayerTable theo bảng quy đổi Layer MEP của người dùng
            try
            {
                ExportLayerTable layerTable = dwgOpt.GetExportLayerTable();
                if (layerTable != null && settings.LayerMappings != null && settings.LayerMappings.Count > 0)
                {
                    List<CadLayerMappingItem> ductMaps = new List<CadLayerMappingItem>();
                    List<CadLayerMappingItem> pipeMaps = new List<CadLayerMappingItem>();
                    List<CadLayerMappingItem> equipMaps = new List<CadLayerMappingItem>();
                    List<CadLayerMappingItem> elecMaps = new List<CadLayerMappingItem>();

                    int allDucts = 0, allPipes = 0; // kể cả dòng bỏ tích
                    for (int i = 0; i < settings.LayerMappings.Count; i++)
                    {
                        CadLayerMappingItem m = settings.LayerMappings[i];
                        if (m != null && m.CategoryGroup == MepCategoryGroup.Ducts) allDucts++;
                        if (m != null && m.CategoryGroup == MepCategoryGroup.Pipes) allPipes++;
                        if (m != null && m.IsEnabled && !string.IsNullOrEmpty(m.TargetCadLayerName))
                        {
                            if (m.CategoryGroup == MepCategoryGroup.Ducts) ductMaps.Add(m);
                            else if (m.CategoryGroup == MepCategoryGroup.Pipes) pipeMaps.Add(m);
                            else if (m.CategoryGroup == MepCategoryGroup.Equipment) equipMaps.Add(m);
                            else if (m.CategoryGroup == MepCategoryGroup.Electrical) elecMaps.Add(m);
                        }
                    }

                    // A. NHÓM ỐNG NƯỚC (PIPES)
                    if (pipeMaps.Count > 0)
                    {
                        CadLayerMappingItem p0 = pipeMaps[0];
                        string pLay = p0.TargetCadLayerName;
                        int pCol = p0.ColorNumber > 0 && p0.ColorNumber <= 255 ? p0.ColorNumber : 7;

                        ApplyLayerMappingToCategories(layerTable, new string[] { "Pipe", "Ống nước", "Sprinkler", "Đầu phun" }, pLay, pCol, allPipes > 1);
                    }

                    // B. NHÓM ỐNG GIÓ (DUCTS)
                    if (ductMaps.Count > 0)
                    {
                        CadLayerMappingItem d0 = ductMaps[0];
                        string dLay = d0.TargetCadLayerName;
                        int dCol = d0.ColorNumber > 0 && d0.ColorNumber <= 255 ? d0.ColorNumber : 7;

                        ApplyLayerMappingToCategories(layerTable, new string[] { "Duct", "Ống gió", "Air Terminal", "Miệng gió" }, dLay, dCol, allDucts > 1);
                    }

                    // C. NHÓM THIẾT BỊ (EQUIPMENT)
                    if (equipMaps.Count > 0)
                    {
                        CadLayerMappingItem e0 = equipMaps[0];
                        ApplyLayerMappingToCategories(layerTable, new string[] { "Mechanical Equipment", "Thiết bị" }, e0.TargetCadLayerName, e0.ColorNumber, false);
                    }

                    // D. NHÓM ĐIỆN (ELECTRICAL)
                    if (elecMaps.Count > 0)
                    {
                        for (int e = 0; e < elecMaps.Count; e++)
                        {
                            CadLayerMappingItem em = elecMaps[e];
                            if (em.RevitSystemName.IndexOf("Tray", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                em.TargetCadLayerName.IndexOf("TRAY", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                ApplyLayerMappingToCategories(layerTable, new string[] { "Cable Tray", "Máng cáp" }, em.TargetCadLayerName, em.ColorNumber, false);
                            }
                            else
                            {
                                ApplyLayerMappingToCategories(layerTable, new string[] { "Conduit", "Ống luồn" }, em.TargetCadLayerName, em.ColorNumber, false);
                            }
                        }
                    }

                    dwgOpt.SetExportLayerTable(layerTable);
                }
            }
            catch { }

            return dwgOpt;
        }

        private static void ApplyLayerMappingToCategories(
            ExportLayerTable table,
            string[] categoryKeywords,
            string targetLayerName,
            int targetColorNumber,
            bool addSystemTypeModifier)
        {
            if (table == null || categoryKeywords == null || categoryKeywords.Length == 0 || string.IsNullOrEmpty(targetLayerName)) return;

            try
            {
                ICollection<ExportLayerKey> keys = table.GetKeys();
                if (keys != null)
                {
                    foreach (ExportLayerKey k in keys)
                    {
                        if (k == null || string.IsNullOrEmpty(k.CategoryName)) continue;

                        bool match = false;
                        for (int i = 0; i < categoryKeywords.Length; i++)
                        {
                            if (k.CategoryName.IndexOf(categoryKeywords[i], StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                match = true;
                                break;
                            }
                        }

                        if (match)
                        {
                            ExportLayerInfo info = table.GetExportLayerInfo(k);
                            if (info != null)
                            {
                                // Nhiều hệ thống: giữ tên layer gốc của Revit, chỉ nối thêm tên hệ thống để CadLayerRemap nhận ra từng hệ thống.
                                // Đặt tên theo hệ thống đầu tiên thì mọi hệ thống bị nhận thành nó.
                                if (!addSystemTypeModifier)
                                {
                                    info.LayerName = targetLayerName;
                                    info.ColorNumber = targetColorNumber;
                                    info.CutLayerName = targetLayerName;
                                    info.CutColorNumber = targetColorNumber;
                                }

                                info.ClearLayerModifiers();
                                info.ClearCutLayerModifiers();

                                if (addSystemTypeModifier)
                                {
                                    try
                                    {
                                        LayerModifier modSys = new LayerModifier(ModifierType.SystemType, "-");
                                        info.AddLayerModifier(modSys);
                                        info.AddCutLayerModifier(modSys);
                                    }
                                    catch { }
                                }

                                table[k] = info;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        /// <summary>
        /// Lấy thông tin View Đang Vẽ (Active View) làm lựa chọn mặc định theo chỉ đạo của Sếp Hồ
        /// </summary>
        public static CadExportTargetItem GetActiveViewTarget(Document doc)
        {
            if (doc == null || doc.ActiveView == null) return null;
            View av = doc.ActiveView;
            if (av.IsTemplate) return null;

            string typeName = av.ViewType.ToString();
            string num = string.Empty;
            ViewSheet vs = av as ViewSheet;
            if (vs != null)
            {
                typeName = "Sheet";
                num = vs.SheetNumber;
            }

            return new CadExportTargetItem(av.Id, num, av.Name, typeName, true);
        }

        /// <summary>
        /// Lấy toàn bộ danh sách các Sheet (Bản Vẽ) trong dự án Revit
        /// </summary>
        public static List<CadExportTargetItem> GetProjectSheetTargets(Document doc)
        {
            List<CadExportTargetItem> list = new List<CadExportTargetItem>();
            if (doc == null) return list;

            try
            {
                FilteredElementCollector col = new FilteredElementCollector(doc)
                    .OfClass(typeof(ViewSheet));

                foreach (Element e in col)
                {
                    ViewSheet vs = e as ViewSheet;
                    if (vs != null && !vs.IsTemplate)
                    {
                        list.Add(new CadExportTargetItem(vs.Id, vs.SheetNumber, vs.Name, "Sheet", false));
                    }
                }
            }
            catch { }

            list.Sort(delegate(CadExportTargetItem a, CadExportTargetItem b)
            {
                return StringComparer.OrdinalIgnoreCase.Compare(a.ItemNumber, b.ItemNumber);
            });

            return list;
        }

        /// <summary>
        /// Lấy danh sách các View trực tiếp trong dự án (Mặt bằng FloorPlan, CeilingPlan, 3D, Mặt cắt Section...)
        /// theo chỉ đạo của Sếp Hồ để xuất CAD mà không cần đưa vào Sheet
        /// </summary>
        public static List<CadExportTargetItem> GetProjectViewTargets(Document doc)
        {
            List<CadExportTargetItem> list = new List<CadExportTargetItem>();
            if (doc == null) return list;

            try
            {
                FilteredElementCollector col = new FilteredElementCollector(doc)
                    .OfClass(typeof(View));

                foreach (Element e in col)
                {
                    View v = e as View;
                    if (v == null || v.IsTemplate) continue;

                    // Bỏ qua ViewSheet (đã có ở mục Sheet riêng) và View nội bộ không xuất được
                    if (v is ViewSheet) continue;
                    if (v.ViewType == ViewType.Internal ||
                        v.ViewType == ViewType.ProjectBrowser ||
                        v.ViewType == ViewType.SystemBrowser ||
                        v.ViewType == ViewType.DrawingSheet)
                    {
                        continue;
                    }

                    string typeStr = v.ViewType.ToString();
                    list.Add(new CadExportTargetItem(v.Id, string.Empty, v.Name, typeStr, false));
                }
            }
            catch { }

            list.Sort(delegate(CadExportTargetItem a, CadExportTargetItem b)
            {
                int c = StringComparer.OrdinalIgnoreCase.Compare(a.CategoryOrType, b.CategoryOrType);
                if (c != 0) return c;
                return StringComparer.OrdinalIgnoreCase.Compare(a.ItemName, b.ItemName);
            });

            return list;
        }

        /// <summary>Tên file DWG (chưa có đuôi). Khung nhìn không có số hiệu thì dùng tên. Trùng tên trong cùng lần xuất thì thêm loại, rồi thêm số.</summary>
        public static string MakeFileName(string number, string name, string kind, string project, int rule, HashSet<string> used)
        {
            string s = name ?? "";
            if (!string.IsNullOrEmpty(number)) s = rule == 1 ? (string.IsNullOrEmpty(project) ? "" : project + "_") + number : rule == 2 ? s : number + " - " + s;
            else if (rule == 1 && !string.IsNullOrEmpty(project)) s = project + "_" + s;
            s = SheetExportCadPdfService.SanitizeFileName(s);
            string t = s;
            if (used.Contains(t.ToLowerInvariant()) && !string.IsNullOrEmpty(kind)) t = s = SheetExportCadPdfService.SanitizeFileName(kind) + " - " + s;
            for (int i = 2; used.Contains(t.ToLowerInvariant()); i++) t = s + " (" + i + ")";
            used.Add(t.ToLowerInvariant());
            return t;
        }

        /// <summary>Kết quả một lần xuất: phần Revit (Ok, Failed, Files) và phần đổi layer.</summary>
        public class ExportReport
        {
            public int Ok, Remapped;
            public bool NoAutoCad;
            public string Error = "";
            public readonly List<string> Failed = new List<string>(), Files = new List<string>(), Notes = new List<string>();
            /// <summary>Đối tượng Revit thuộc hệ thống nào, theo ID.</summary>
            public Dictionary<long, CadOwner> Owners = new Dictionary<long, CadOwner>();
            /// <summary>Hệ thống đã tích nhưng không thấy nét nào trong file.</summary>
            public readonly List<string> Missing = new List<string>();
        }

        /// <summary>Phần chạy trong Revit: xuất từng bản vẽ ra DWG.</summary>
        public static ExportReport ExportFiles(Document doc, IList<ElementId> ids, CadExportMepSettings settings)
        {
            ExportReport rep = new ExportReport();
            string folder = settings.TargetFolder;
            Directory.CreateDirectory(folder);
            Dictionary<string, DateTime> before = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.GetFiles(folder, "*.dwg")) before[f] = File.GetLastWriteTimeUtc(f);
            try { rep.Owners = Owners(doc, ids); } catch (Exception ex) { HDToolWeb.Log("Xuất CAD, đọc hệ thống theo ID lỗi: " + ex.Message); }
            DWGExportOptions opt = BuildDwgExportOptions(doc, settings);
            string project = "";
            try { project = doc.ProjectInformation.Number; } catch { }
            if (string.IsNullOrEmpty(project)) project = doc.Title;
            HashSet<string> used = new HashSet<string>();
            foreach (ElementId id in ids)
            {
                View v = doc.GetElement(id) as View;
                if (v == null) { rep.Failed.Add("(đã bị xóa)"); continue; }
                ViewSheet vs = v as ViewSheet;
                string name = MakeFileName(vs == null ? "" : vs.SheetNumber, v.Name, CropAlignWebForm.KindOf(v), project, settings.NamingRule, used);
                List<ElementId> one = new List<ElementId>(); one.Add(id);
                bool ok = false;
                try { ok = doc.Export(folder, name, one, opt); } catch (Exception ex) { rep.Error = ex.Message; }
                if (!ok) try { ok = doc.Export(folder, null, one, opt); } catch (Exception ex) { rep.Error = ex.Message; }
                if (!ok)
                {
                    try
                    {
                        DWGExportOptions clean = new DWGExportOptions();
                        clean.MergedViews = settings.MergedViews; clean.TargetUnit = ExportUnit.Millimeter; clean.Colors = ExportColorMode.IndexColors; clean.FileVersion = settings.CadVersion;
                        ok = doc.Export(folder, null, one, clean);
                    }
                    catch (Exception ex) { rep.Error = ex.Message; }
                }
                if (ok) rep.Ok++; else rep.Failed.Add(vs == null ? v.Name : vs.SheetNumber);
            }
            foreach (string f in Directory.GetFiles(folder, "*.dwg"))
            {
                DateTime t;
                if (!before.TryGetValue(f, out t) || t != File.GetLastWriteTimeUtc(f)) rep.Files.Add(f);
            }
            return rep;
        }

        /// <summary>Phần chạy ngoài Revit (gọi được ở luồng phụ): đổi layer các file vừa xuất.</summary>
        public static void RemapFiles(ExportReport rep, IList<CadLayerMappingItem> maps, Action<int> done)
        {
            bool any = false;
            if (maps != null) foreach (CadLayerMappingItem m in maps) if (m.IsEnabled) any = true;
            if (rep.Files.Count == 0 || !any) return;
            int[] sum = new int[maps.Count];
            StringBuilder log = new StringBuilder();
            foreach (CadRemapResult r in CadLayerRemap.RunAll(rep.Files, maps, rep.Owners, done))
            {
                if (r.Ok) rep.Remapped++;
                if (r.NoAutoCad) rep.NoAutoCad = true;
                if (r.Message.Length > 0 && !r.NoAutoCad) rep.Notes.Add(Path.GetFileName(r.File) + ": " + r.Message);
                for (int i = 0; i < r.Count.Length; i++) sum[i] += r.Count[i];
                log.Append(Path.GetFileName(r.File)).Append(": còn lại ").AppendLine(string.Join("; ", r.Left.ToArray()));
            }
            if (rep.Remapped == 0) return;
            for (int i = 0; i < maps.Count; i++)
                if (maps[i].IsEnabled && !string.IsNullOrEmpty(maps[i].TargetCadLayerName) && sum[i] == 0) rep.Missing.Add(maps[i].RevitSystemName);
            if (rep.Missing.Count > 0) HDToolWeb.Log("Xuất CAD, chưa nhận ra hệ thống: " + string.Join(", ", rep.Missing.ToArray()) + "\r\n" + log);
        }

        /// <summary>Câu báo kết quả, một dòng.</summary>
        public static string Summary(ExportReport r, string folder)
        {
            if (r.Ok == 0) return "Revit không xuất được bản vẽ nào." + (r.Error.Length > 0 ? " " + r.Error : "");
            string s = "Đã xuất " + r.Ok + " bản vẽ vào " + folder;
            if (r.NoAutoCad) s += ". Máy không có AutoCAD nên layer giữ như Revit";
            else if (r.Remapped > 0) s += ", đổi layer " + r.Remapped + " / " + r.Files.Count + " file";
            s += ".";
            if (r.Failed.Count > 0) s += " Không xuất được: " + string.Join(", ", r.Failed.ToArray()) + ".";
            if (r.Missing.Count > 0) s += " Không thấy nét của: " + string.Join(", ", r.Missing.ToArray()) + ".";
            if (r.Notes.Count > 0) s += " " + string.Join(". ", r.Notes.ToArray()) + ".";
            return s;
        }

        /// <summary>Xuất và đổi layer liền một mạch (form cũ dùng).</summary>
        public static bool ExportViewsToCad(Document doc, IList<ElementId> viewOrSheetIds, CadExportMepSettings settings, out string resultMessage)
        {
            resultMessage = "";
            if (doc == null || settings == null) { resultMessage = "Document Revit không hợp lệ."; return false; }
            if (viewOrSheetIds == null || viewOrSheetIds.Count == 0) { resultMessage = "Vui lòng chọn ít nhất 1 Bản Vẽ (Sheet) hoặc View để xuất CAD."; return false; }
            if (string.IsNullOrEmpty(settings.TargetFolder)) settings.TargetFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "HDTOOL_MEP_CAD_EXPORTS");
            try
            {
                ExportReport r = ExportFiles(doc, viewOrSheetIds, settings);
                RemapFiles(r, settings.LayerMappings, null);
                resultMessage = Summary(r, settings.TargetFolder);
                if (r.Ok > 0 && settings.OpenFolderAfter) try { Process.Start(new ProcessStartInfo(settings.TargetFolder) { UseShellExecute = true }); } catch { }
                return r.Ok > 0;
            }
            catch (Exception ex) { resultMessage = "Lỗi trong quá trình xuất CAD: " + ex.Message; return false; }
        }
    }
}
