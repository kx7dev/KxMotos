// @category KxMotos
import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.*;
import ghidra.app.cmd.disassemble.DisassembleCommand;
import ghidra.program.model.address.*;
import ghidra.program.model.data.*;
import ghidra.program.model.listing.*;
import ghidra.program.model.symbol.SourceType;
import java.nio.file.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public class ExportarFisica extends GhidraScript {
    private DataType vec;
    private long base;
    private Address rva(long value) { return toAddr(base + value); }
    private DataType dtype(char code) {
        if (code == 'f') return FloatDataType.dataType;
        if (code == 'd') return DoubleDataType.dataType;
        if (code == 'v') return VoidDataType.dataType;
        return PointerDataType.dataType;
    }
    public void run() throws Exception {
        String[] args = getScriptArgs();
        base=currentProgram.getImageBase().getOffset();
        println("Base de importacao ELF: "+Long.toHexString(base));
        StructureDataType v = new StructureDataType("PG2Vector3",0);
        v.add(FloatDataType.dataType,"x",null); v.add(FloatDataType.dataType,"y",null); v.add(FloatDataType.dataType,"z",null);
        vec = currentProgram.getDataTypeManager().addDataType(v,DataTypeConflictHandler.DEFAULT_HANDLER);
        List<String[]> selected = new ArrayList<>();
        Set<Long> addresses = new HashSet<>();
        for (String line : Files.readAllLines(Paths.get(args[0]), StandardCharsets.UTF_8)) {
            String[] cols=line.split("\t",5); selected.add(cols); addresses.add(Long.parseLong(cols[0],16));
        }
        Map<Long,String[]> symbols = new HashMap<>();
        for (String line : Files.readAllLines(Paths.get(args[1]), StandardCharsets.UTF_8)) {
            String[] cols=line.split("\t",5); symbols.put(Long.parseLong(cols[0],16),cols);
        }
        // Limita o corpo pelo próximo método do dump. Sem isso o fluxo após os throw helpers
        // ainda não tipados pode englobar os métodos seguintes e inutilizar a decompilação.
        for (String[] cols : symbols.values()) {
            Address at=rva(Long.parseLong(cols[0],16));
            AddressSet body=new AddressSet(at,at.add(Long.parseLong(cols[4])-1));
            Function f=getFunctionAt(at);
            if(f==null) f=currentProgram.getFunctionManager().createFunction(null,at,body,SourceType.USER_DEFINED);
            else f.setBody(body);
            addresses.add(Long.parseLong(cols[0],16));
            new DisassembleCommand(at,body,true).applyTo(currentProgram,monitor);
        }
        for(long n:new long[]{0x28c1a68L,0x28c1a70L}) {
            Address at=rva(n); Function f=getFunctionAt(at);
            if(f==null) f=currentProgram.getFunctionManager().createFunction("Throw_"+Long.toHexString(n),at,new AddressSet(at,at.add(3)),SourceType.USER_DEFINED);
            f.setNoReturn(true);
        }
        for (long n : addresses) {
            String[] cols=symbols.get(n); if(cols==null) continue;
            Address at=rva(n); Function f=getFunctionAt(at);
            if(f==null) { disassemble(at); f=createFunction(at,null); }
            if(f==null) continue;
            f.setName(cols[1].replaceAll("[^a-zA-Z0-9_]","_")+"_"+Long.toHexString(n),SourceType.USER_DEFINED);
            String sig=cols[2]; if(sig.isEmpty())continue;
            DataType ret=dtype(sig.charAt(0));
            if(cols[3].startsWith("UnityEngine_Vector3")) ret=vec;
            f.setReturnType(ret,SourceType.USER_DEFINED);
            List<Parameter> params=new ArrayList<>();
            for(int i=1;i<sig.length();i++) params.add(new ParameterImpl("p"+i,dtype(sig.charAt(i)),currentProgram));
            try { f.replaceParameters(params,Function.FunctionUpdateType.DYNAMIC_STORAGE_ALL_PARAMS,true,SourceType.USER_DEFINED); }
            catch(Exception ignored){}
        }
        DecompInterface decomp=new DecompInterface();
        decomp.openProgram(currentProgram);
        StringBuilder out=new StringBuilder("// Base da importacao ELF: "+Long.toHexString(base)+"\n");
        for(String[] cols:selected) {
            if(cols[1].contains("get_") || cols[1].contains("set_")) continue;
            Function f=getFunctionAt(rva(Long.parseLong(cols[0],16)));
            if(f==null)continue;
            println("Decompilando "+cols[1]);
            out.append("\n// ===== ").append(cols[1]).append(" @ ").append(cols[0]).append(" =====\n");
            DecompileResults r=decomp.decompileFunction(f,45,monitor);
            if(r.decompileCompleted())out.append(r.getDecompiledFunction().getC());
            else out.append("// FALHOU: ").append(r.getErrorMessage());
            Files.writeString(Paths.get(args[2]),out.toString(),StandardCharsets.UTF_8);
        }
        Files.writeString(Paths.get(args[2]),out.toString(),StandardCharsets.UTF_8);
        decomp.dispose();
        println("Fisica exportada em "+args[2]);
    }
}
