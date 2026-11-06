import bpy
for m in bpy.data.materials:
 print(m.name)
 if m.use_nodes:
  for l in m.node_tree.links:print(l.from_node.name,l.from_socket.name,'->',l.to_node.name,l.to_socket.name)
