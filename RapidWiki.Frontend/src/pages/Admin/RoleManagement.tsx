import { useState, type FormEvent } from "react";
import { createRole, listRoles, updateRole, type AccessRole } from "@/services/roleService";
import { useToast } from "@/contexts/ToastContext";
import { getOperationError } from "@/api/operationError";
import styles from "./Admin.module.css";

interface RoleManagementProps {
    roles: AccessRole[];
    catalogo: string[];
    onChange: (access: { roles: AccessRole[]; catalogo: string[] }) => void;
}

export function RoleManagement({ roles, catalogo, onChange }: RoleManagementProps) {
    const notify = useToast();
    const [name, setName] = useState("");
    const [level, setLevel] = useState("leitor");
    const [editing, setEditing] = useState<AccessRole>();
    const [pending, setPending] = useState(false);

    async function save(event: FormEvent, operation: () => Promise<void>, done: () => void) {
        event.preventDefault();
        setPending(true);
        try {
            await operation();
            done();
            onChange(await listRoles());
            notify({ type: "success", message: "Role salva." });
        } catch (error) {
            const message = getOperationError(error, "Não foi possível concluir a operação.");
            if (message) notify({ type: "error", message });
        } finally {
            setPending(false);
        }
    }

    return (
        <>
            <form className={styles.form} onSubmit={event => void save(event,
                () => createRole(name, level), () => setName(""))}>
                <label>Nome da nova role
                    <input required maxLength={256} value={name}
                        onChange={event => setName(event.target.value)} />
                </label>
                <label>Nível
                    <select value={level} onChange={event => setLevel(event.target.value)}>
                        <option value="leitor">Leitor</option>
                        <option value="editor">Editor</option>
                        <option value="gestor">Gestor</option>
                    </select>
                </label>
                <button className={styles.primaryButton} disabled={pending || !name.trim()}>Criar role</button>
            </form>
            <ul>
                {roles.map(role => <li key={role.id}>
                    {role.nome === "User" ? "Leitor" : role.nome} ({role.nivel})
                    <button type="button" disabled={pending}
                        onClick={() => setEditing(role)}>
                        {role.nivel === "admin" ? "Consultar permissões" : "Editar permissões"}
                    </button>
                </li>)}
            </ul>
            {editing && <form className={styles.form} onSubmit={event => void save(event,
                () => updateRole(editing.id, editing.permissoes), () => setEditing(undefined))}>
                <fieldset disabled={pending || editing.nivel === "admin"}>
                    <legend>Permissões de {editing.nome === "User" ? "Leitor" : editing.nome}</legend>
                    {(editing.nivel === "admin" ? editing.permissoes : catalogo).map(permission => (
                        <div key={permission}><label>
                            <input type="checkbox" checked={editing.permissoes.includes(permission)}
                                disabled={permission.startsWith("sessao.")}
                                onChange={event => setEditing({
                                    ...editing,
                                    permissoes: event.target.checked
                                        ? [...editing.permissoes, permission]
                                        : editing.permissoes.filter(value => value !== permission),
                                })} />
                            {permission}
                        </label></div>
                    ))}
                </fieldset>
                {editing.nivel !== "admin" && <button className={styles.primaryButton} disabled={pending}>Salvar permissões</button>}
                <button type="button" disabled={pending} onClick={() => setEditing(undefined)}>Fechar</button>
            </form>}
        </>
    );
}
