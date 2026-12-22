import { useState, type FormEvent } from "react";
import { createRole, listRoles, updateRole, type AccessRole } from "@/services/roleService";
import { useToast } from "@/contexts/ToastContext";
import { getOperationError } from "@/api/operationError";
import { Button, Checkbox, Field, Input } from "@/design-system/Controls";
import { Select } from "@/design-system/Selectors";
import { Badge, Callout, EmptyState } from "@/design-system/Feedback";
import styles from "./Admin.module.css";

interface RoleManagementProps {
    roles: AccessRole[];
    catalogo: string[];
    onChange: (access: { roles: AccessRole[]; catalogo: string[] }) => void;
}

const levels: Record<string, string> = { leitor: "Leitor", editor: "Editor", gestor: "Gestor", admin: "Admin" };
const roleName = (role: AccessRole) => role.nome === "User" ? "Leitor" : role.nome;

export function RoleManagement({ roles, catalogo, onChange }: RoleManagementProps) {
    const notify = useToast();
    const [name, setName] = useState("");
    const [level, setLevel] = useState("leitor");
    const [editing, setEditing] = useState<AccessRole>();
    const [search, setSearch] = useState("");
    const [pending, setPending] = useState(false);
    const [error, setError] = useState<{ form: "create" | "permissions"; message: string }>();
    const permissions = (editing?.nivel === "admin" ? editing.permissoes : catalogo)
        .filter(permission => permission.toLowerCase().includes(search.trim().toLowerCase()));

    async function save(event: FormEvent, form: "create" | "permissions", operation: () => Promise<void>, done: () => void) {
        event.preventDefault();
        if (pending) return;
        setPending(true);
        setError(undefined);
        try {
            await operation();
            done();
            notify({ type: "success", message: form === "create" ? "Cargo criado." : "Permissões salvas." });
            try {
                onChange(await listRoles());
            } catch (error) {
                const message = getOperationError(error, "A alteração foi salva, mas a lista de cargos não pôde ser atualizada.");
                if (message) notify({ type: "warning", message });
            }
        } catch (error) {
            const message = getOperationError(error, "Não foi possível concluir a operação.");
            if (message) setError({ form, message });
        } finally {
            setPending(false);
        }
    }

    return (
        <>
            <section className={styles.panel} aria-labelledby="new-role-title">
                <h2 id="new-role-title">Novo cargo</h2>
                <form className={styles.toolbar} onSubmit={event => void save(event, "create",
                    () => createRole(name, level), () => setName(""))}>
                    <Field label="Nome do cargo" required>{props => <Input {...props} maxLength={256} value={name}
                        onChange={event => setName(event.target.value)} />}</Field>
                    <Field label="Nível de acesso">{props => <Select {...props} value={level}
                        onValueChange={choice => setLevel(choice)}
                        options={[
                            { value: "leitor", label: "Leitor" },
                            { value: "editor", label: "Editor" },
                            { value: "gestor", label: "Gestor" },
                        ]} />}</Field>
                    <Button variant="primary" type="submit" disabled={pending || !name.trim()}>Criar cargo</Button>
                </form>
                {error?.form === "create" && <Callout tone="danger" role="alert" title={error.message} />}
            </section>
            <div className={styles.roleLayout}>
                <section className={styles.panel} aria-labelledby="roles-title">
                    <h2 id="roles-title">Cargos cadastrados</h2>
                    {roles.length === 0 ? <EmptyState title="Nenhum cargo cadastrado" description="Crie um cargo para configurar o acesso." /> :
                        <ul className={styles.categoryList}>
                            {roles.map(role => <li key={role.id} className={styles.categoryRow}>
                                <div className={styles.badges}><strong>{roleName(role)}</strong><Badge>{levels[role.nivel] ?? role.nivel}</Badge></div>
                                <Button disabled={pending} aria-pressed={editing?.id === role.id}
                                    aria-label={`${role.nivel === "admin" ? "Consultar" : "Editar"} permissões de ${roleName(role)}`}
                                    onClick={() => { setSearch(""); setEditing(role); setError(undefined); }}>
                                    {role.nivel === "admin" ? "Consultar permissões" : "Editar permissões"}
                                </Button>
                            </li>)}
                        </ul>}
                </section>
                {editing && <form className={styles.panel} aria-label="Permissões do cargo" onSubmit={event => void save(event, "permissions",
                    () => updateRole(editing.id, editing.permissoes), () => setEditing(undefined))}>
                    <h2>Permissões de {roleName(editing)}</h2>
                    {editing.nivel === "admin" && <Callout title="Permissões de administrador disponíveis para consulta." />}
                    <Field label="Buscar permissões">{props => <Input {...props} type="search" value={search}
                        onChange={event => setSearch(event.target.value)} />}</Field>
                    <p role="status" className={styles.hint}>{editing.permissoes.length} permissões selecionadas</p>
                    <fieldset className={styles.permissionList} disabled={pending || editing.nivel === "admin"}>
                        <legend className={styles.visuallyHidden}>Permissões</legend>
                        {permissions.length ? permissions.map(permission => <Checkbox key={permission}
                            checked={editing.permissoes.includes(permission)} disabled={permission.startsWith("sessao.")}
                            onChange={event => setEditing({
                                ...editing,
                                permissoes: event.target.checked
                                    ? [...editing.permissoes, permission]
                                    : editing.permissoes.filter(value => value !== permission),
                            })}>{permission}</Checkbox>) : <p>Nenhuma permissão encontrada.</p>}
                    </fieldset>
                    {error?.form === "permissions" && <Callout tone="danger" role="alert" title={error.message} />}
                    <div className={styles.actions}>
                        {editing.nivel !== "admin" && <Button type="submit" variant="primary" disabled={pending}>Salvar permissões</Button>}
                        <Button disabled={pending} onClick={() => setEditing(undefined)}>Fechar</Button>
                    </div>
                </form>}
            </div>
        </>
    );
}
