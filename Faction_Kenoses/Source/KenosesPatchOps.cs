using System.Xml;
using Verse;

namespace Kenoses
{
    /// <summary>
    /// Custom patch operation: clones an existing Custom Base Framework SettlementPlanDef and
    /// turns the copy into a faction-specific Kenoses plan (defName/label/factionTags rewritten,
    /// forAllFactions disabled, excludeFactions removed).
    /// </summary>
    public class PatchOperationClonePlan : PatchOperation
    {
        public string xpath;
        public string newDefName;
        public string newLabel;
        public string factionTag;

        protected override bool ApplyWorker(XmlDocument xml)
        {
            if (xml == null || xpath.NullOrEmpty() || newDefName.NullOrEmpty())
            {
                return false;
            }
            XmlNode source = xml.SelectSingleNode(xpath);
            if (source == null || source.ParentNode == null)
            {
                return false;
            }
            XmlNode clone = source.CloneNode(true);
            if (!SetSingleChild(xml, clone, "defName", newDefName))
            {
                return false;
            }
            if (!newLabel.NullOrEmpty())
            {
                SetSingleChild(xml, clone, "label", newLabel);
            }
            // Only this faction may use the plan (and other factions must not roll it).
            XmlNode forAll = clone.SelectSingleNode("forAllFactions");
            if (forAll != null)
            {
                forAll.InnerText = "false";
            }
            else
            {
                SetSingleChild(xml, clone, "forAllFactions", "false");
            }
            XmlNode exclude = clone.SelectSingleNode("excludeFactions");
            if (exclude != null)
            {
                clone.RemoveChild(exclude);
            }
            XmlNode tags = clone.SelectSingleNode("factionTags");
            if (tags != null)
            {
                clone.RemoveChild(tags);
            }
            if (!factionTag.NullOrEmpty())
            {
                XmlElement tagsEl = xml.CreateElement("factionTags");
                XmlElement li = xml.CreateElement("li");
                li.InnerText = factionTag;
                tagsEl.AppendChild(li);
                XmlNode anchor = clone.SelectSingleNode("forAllFactions");
                if (anchor != null)
                {
                    clone.InsertBefore(tagsEl, anchor);
                }
                else
                {
                    clone.AppendChild(tagsEl);
                }
            }
            XmlNode share = clone.SelectSingleNode("share");
            if (share != null)
            {
                share.InnerText = "0";
            }
            source.ParentNode.InsertAfter(clone, source);
            return true;
        }

        private static bool SetSingleChild(XmlDocument xml, XmlNode parent, string name, string value)
        {
            XmlNode node = parent.SelectSingleNode(name);
            if (node != null)
            {
                node.InnerText = value;
                return true;
            }
            XmlElement el = xml.CreateElement(name);
            el.InnerText = value;
            parent.AppendChild(el);
            return true;
        }
    }
}
