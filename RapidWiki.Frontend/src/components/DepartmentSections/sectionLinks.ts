import { Files, FileText, Network } from "lucide-react";

export const departmentSections = [
    { segment: "procedures", label: "Procedimentos", Icon: FileText },
    { segment: "mind-maps", label: "Mapas mentais", Icon: Network },
    { segment: "arquivos", label: "Arquivos", Icon: Files },
] as const;
